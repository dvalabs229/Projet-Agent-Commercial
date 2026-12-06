#!/bin/bash
# 24Agent (Agent24) : point d'entrée du conteneur (étape 8C).
# Lance DEUX processus dans le même conteneur : wuzapi (passerelle WhatsApp, 127.0.0.1:8080, jamais exposé) puis l'application.
#   1. wuzapi démarre en arrière-plan ;
#   2. on attend (60 secondes au plus) qu'il réponde en HTTP : l'application configure le webhook de chaque commerce
#      auprès de wuzapi dès son démarrage, wuzapi doit donc déjà répondre ;
#   3. l'application démarre ;
#   4. si l'un des deux s'arrête, l'autre est arrêté et le script sort en erreur (Render redémarre alors le conteneur) ;
#      sur SIGTERM (arrêt demandé par Render), les deux sont arrêtés proprement.
# Ce script n'écrit rien sur le disque et ne journalise JAMAIS la valeur d'une variable secrète (seulement leurs noms).
# Fins de ligne LF obligatoires (voir .gitattributes). bash est présent dans l'image Debian de .NET.

set -u

journal() { printf '[entrypoint] %s\n' "$*"; }
erreur()  { printf '[entrypoint] ERREUR : %s\n' "$*" >&2; }

WUZAPI_DOSSIER=/opt/wuzapi        # le binaire et son dossier « static » côte à côte
WUZAPI_HOTE=127.0.0.1             # boucle locale uniquement
WUZAPI_PORT_INTERNE=8080
DELAI_ATTENTE_WUZAPI=60           # secondes
DELAI_ARRET_APP=15                # secondes accordées à l'application pour s'arrêter (Render laisse 30 s en tout)
DELAI_ARRET_WUZAPI=8              # secondes accordées à wuzapi

WUZAPI_PID=""
APP_PID=""

# ---------- Arrêt ----------

# Demande l'arrêt d'un processus (SIGTERM), attend sa fin, et le tue (SIGKILL) s'il dépasse le délai.
arreter_processus() {
  local pid="$1" nom="$2" delai="$3"
  [ -n "$pid" ] || return 0
  kill -0 "$pid" 2>/dev/null || return 0      # déjà arrêté
  kill -TERM "$pid" 2>/dev/null
  ( sleep "$delai"; kill -KILL "$pid" 2>/dev/null ) &
  local garde=$!
  wait "$pid" 2>/dev/null
  if kill -0 "$garde" 2>/dev/null; then
    kill "$garde" 2>/dev/null
  else
    erreur "$nom ne s'est pas arrêté en ${delai} s : arrêt forcé"
  fi
  wait "$garde" 2>/dev/null
  return 0
}

# L'application d'abord (elle peut encore parler à wuzapi pendant son arrêt), puis wuzapi.
arreter_les_deux() {
  arreter_processus "$APP_PID" "l'application" "$DELAI_ARRET_APP"
  arreter_processus "$WUZAPI_PID" "wuzapi" "$DELAI_ARRET_WUZAPI"
}

# SIGTERM (Render) ou SIGINT (Ctrl+C en test local) : arrêt propre des deux, sortie normale.
signal_arret() {
  trap '' TERM INT
  journal "signal d'arrêt reçu : arrêt de l'application puis de wuzapi"
  arreter_les_deux
  journal "arrêt terminé"
  exit 0
}
trap signal_arret TERM INT

# ---------- Contrôle de la configuration (les NOMS seulement, jamais les valeurs) ----------

# Variables sans lesquelles wuzapi ou l'application ne peuvent pas fonctionner. Sans DB_*, wuzapi essaierait de créer une base
# SQLite locale (perdue au redémarrage, et le dossier est en lecture seule) : mieux vaut échouer ici avec un message clair.
obligatoires=(
  DB_HOST DB_PORT DB_USER DB_PASSWORD DB_NAME DB_SSLMODE
  WUZAPI_GLOBAL_ENCRYPTION_KEY
  WUZAPI_ADMIN_TOKEN WUZAPI_HMAC_KEY
  ConnectionStrings__Defaut
)
manquantes=()
for nom in "${obligatoires[@]}"; do
  [ -n "${!nom:-}" ] || manquantes+=("$nom")
done
if [ "${#manquantes[@]}" -gt 0 ]; then
  erreur "variables d'environnement manquantes ou vides : ${manquantes[*]}"
  erreur "définissez-les sur Render (Environment) ou avec « docker run -e NOM=... » ; le conteneur s'arrête."
  exit 1
fi

# La clé HMAC de wuzapi est la même que celle de l'application (WUZAPI_HMAC_KEY) : on la dérive ici, une seule valeur à gérer.
if [ -n "${WUZAPI_GLOBAL_HMAC_KEY:-}" ] && [ "$WUZAPI_GLOBAL_HMAC_KEY" != "$WUZAPI_HMAC_KEY" ]; then
  erreur "WUZAPI_GLOBAL_HMAC_KEY est définie avec une valeur différente de WUZAPI_HMAC_KEY : supprimez WUZAPI_GLOBAL_HMAC_KEY (elle est déduite de WUZAPI_HMAC_KEY)."
  exit 1
fi

# Port de l'application : fourni par Render, 10000 par défaut. Jamais 8080 (réservé à wuzapi).
PORT="${PORT:-10000}"
if ! [[ "$PORT" =~ ^[0-9]{1,5}$ ]] || (( 10#$PORT < 1 || 10#$PORT > 65535 )); then
  erreur "PORT doit être un numéro de port entre 1 et 65535 (valeur reçue : « $PORT »)."
  exit 1
fi
PORT=$((10#$PORT))
if [ "$PORT" -eq "$WUZAPI_PORT_INTERNE" ]; then
  erreur "PORT ne peut pas valoir $WUZAPI_PORT_INTERNE : ce port est réservé à wuzapi dans le conteneur."
  exit 1
fi

# ---------- a. wuzapi en arrière-plan, sur 127.0.0.1:8080 uniquement ----------

journal "démarrage de wuzapi sur ${WUZAPI_HOTE}:${WUZAPI_PORT_INTERNE}"
(
  cd "$WUZAPI_DOSSIER" || exit 1
  export WUZAPI_ADDRESS="$WUZAPI_HOTE"
  export WUZAPI_PORT="$WUZAPI_PORT_INTERNE"
  export WUZAPI_GLOBAL_HMAC_KEY="$WUZAPI_HMAC_KEY"
  # wuzapi ne reçoit pas les secrets de l'application (LLM, transcription, médias, base de l'application).
  exec env -u NVIDIA_API_KEY -u ANTHROPIC_API_KEY -u TRANSCRIPTION_API_KEY \
           -u MEDIAS_ACCESS_KEY -u MEDIAS_SECRET_KEY -u ConnectionStrings__Defaut \
           ./wuzapi
) &
WUZAPI_PID=$!

# ---------- b. attente de wuzapi (60 secondes au plus) ----------

# Vrai si wuzapi répond en HTTP (n'importe quel code : il suffit qu'il réponde). Pas de curl dans l'image : /dev/tcp de bash.
wuzapi_repond() {
  (
    exec 3<>"/dev/tcp/${WUZAPI_HOTE}/${WUZAPI_PORT_INTERNE}" || exit 1
    printf 'GET / HTTP/1.0\r\nHost: %s:%s\r\nConnection: close\r\n\r\n' "$WUZAPI_HOTE" "$WUZAPI_PORT_INTERNE" >&3 || exit 1
    IFS= read -r -t 3 ligne <&3 || exit 1
    [[ "$ligne" == HTTP/* ]]
  ) 2>/dev/null
}

journal "attente de wuzapi (${DELAI_ATTENTE_WUZAPI} secondes au plus)"
debut=$SECONDS
pret=0
while (( SECONDS - debut < DELAI_ATTENTE_WUZAPI )); do
  if ! kill -0 "$WUZAPI_PID" 2>/dev/null; then
    wait "$WUZAPI_PID" 2>/dev/null
    erreur "wuzapi s'est arrêté pendant son démarrage (code de sortie $?). Voir ses messages ci-dessus (variables DB_* ? base inaccessible ?)."
    exit 1
  fi
  if wuzapi_repond; then
    pret=1
    break
  fi
  sleep 1
done
if [ "$pret" -ne 1 ]; then
  erreur "wuzapi ne répond pas sur ${WUZAPI_HOTE}:${WUZAPI_PORT_INTERNE} après ${DELAI_ATTENTE_WUZAPI} secondes : arrêt du conteneur."
  arreter_processus "$WUZAPI_PID" "wuzapi" "$DELAI_ARRET_WUZAPI"
  exit 1
fi
journal "wuzapi répond (après $((SECONDS - debut)) s)"

# ---------- c. adresses internes, puis d. l'application ----------

export Wuzapi__BaseUrl="http://${WUZAPI_HOTE}:${WUZAPI_PORT_INTERNE}"
export Wuzapi__WebhookUrl="http://127.0.0.1:${PORT}/webhook/wuzapi"
export ASPNETCORE_URLS="http://0.0.0.0:${PORT}"

cd /app || { erreur "dossier /app introuvable."; arreter_processus "$WUZAPI_PID" "wuzapi" "$DELAI_ARRET_WUZAPI"; exit 1; }
journal "démarrage de l'application sur ${ASPNETCORE_URLS} (webhook wuzapi : ${Wuzapi__WebhookUrl})"
# L'application ne reçoit pas les secrets propres à wuzapi (base de wuzapi, clé de chiffrement). ASPNETCORE_HTTP_PORTS (8080 dans
# l'image .NET) est retirée : ASPNETCORE_URLS la remplace, et 8080 est le port de wuzapi.
env -u DB_PASSWORD -u DB_USER -u DB_HOST -u DB_NAME -u DB_PORT -u DB_SSLMODE \
    -u WUZAPI_GLOBAL_ENCRYPTION_KEY -u WUZAPI_GLOBAL_HMAC_KEY \
    -u ASPNETCORE_HTTP_PORTS -u ASPNETCORE_HTTPS_PORTS \
    dotnet Agent24.dll &
APP_PID=$!
journal "wuzapi (PID $WUZAPI_PID) et application (PID $APP_PID) lancés"

# ---------- e. surveillance : le premier qui s'arrête entraîne l'autre ----------

# « wait -n » rend la main dès qu'un des deux s'arrête ; un SIGTERM interrompt l'attente et déclenche signal_arret (trap).
wait -n
code=$?

if ! kill -0 "$APP_PID" 2>/dev/null; then
  qui="l'application"
elif ! kill -0 "$WUZAPI_PID" 2>/dev/null; then
  qui="wuzapi"
else
  qui="un des processus"
fi
erreur "arrêt inattendu de $qui (code de sortie $code) : arrêt de l'autre processus, Render redémarrera le conteneur."
arreter_les_deux
exit 1
