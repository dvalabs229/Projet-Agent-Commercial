# 24Agent (Agent24) : image unique pour Render gratuit, qui contient l'application ET wuzapi (passerelle WhatsApp).
# wuzapi est compilé ici (étape 2) depuis ses sources, à une version épinglée. Son démarrage à côté de l'application
# (127.0.0.1:8080, jamais exposé) est assuré par le script docker/entrypoint.sh (ENTRYPOINT de l'image finale).

# ---------- Étape 1 : compilation de l'application ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restauration des paquets seule, dans sa propre couche : elle n'est refaite que si Agent24.csproj change.
COPY Agent24.csproj ./
RUN dotnet restore Agent24.csproj

# Le reste du code (bin et obj sont exclus par .dockerignore : ils ne viennent pas écraser la restauration ci-dessus).
COPY . .
RUN dotnet publish Agent24.csproj -c Release -o /app/publish --no-restore

# ---------- Étape 2 : compilation de wuzapi (Go) ----------
# Image « bookworm » (Debian 12, glibc 2.36) : un binaire compilé ici tourne sur toute glibc plus récente, jamais l'inverse.
FROM golang:1.26-bookworm AS wuzapi-build

# Version ÉPINGLÉE de wuzapi : release v1.1.1 = commit db621dd. C'est le commit qui fait foi (un tag peut être déplacé) :
# le build échoue si le commit récupéré n'est pas exactement celui-là. Pour changer de version, modifier les DEUX valeurs ensemble.
ARG WUZAPI_VERSION=v1.1.1
ARG WUZAPI_COMMIT=db621dd057259ae68e2fa2e8cdab5aba755a1c49

# GOTOOLCHAIN=local : Go ne télécharge jamais un autre compilateur en douce (si go.mod en exigeait un plus récent, le build échoue franchement).
# CGO_ENABLED=1 : comme le Dockerfile officiel de wuzapi (le compilateur C est déjà dans l'image golang).
ENV GOTOOLCHAIN=local \
    CGO_ENABLED=1 \
    GIT_TERMINAL_PROMPT=0
WORKDIR /src

# Récupération du commit précis (un seul commit, sans l'historique).
RUN echo "wuzapi ${WUZAPI_VERSION} (${WUZAPI_COMMIT})" \
    && git init -q . \
    && git remote add origin https://github.com/asternic/wuzapi.git \
    && git fetch -q --depth 1 origin "${WUZAPI_COMMIT}" \
    && git checkout -q FETCH_HEAD \
    && test "$(git rev-parse HEAD)" = "${WUZAPI_COMMIT}"

# Correctif Supabase. wuzapi vérifie l'existence de ses tables dans information_schema SANS filtrer le schéma (migrations.go).
# Sur Supabase il trouve storage.migrations et auth.users (tables de Supabase), croit que les siennes existent déjà, ne les crée
# pas, puis s'arrête avec « relation "migrations" does not exist ». On limite donc chaque vérification au schéma courant.
# Le commit étant épinglé, le nombre de remplacements est connu (19) : le build échoue s'il diffère (sources modifiées).
RUN sed -i "s/WHERE table_name = /WHERE table_schema = current_schema() AND table_name = /g" migrations.go \
    && test "$(grep -c 'table_schema = current_schema()' migrations.go)" = "19"

# Modules Go dans leur propre couche (go.sum fixe les empreintes : un module altéré fait échouer le build).
RUN go mod download

# Garde-fou : le build échoue si les sources épinglées ne lisent pas une des variables d'environnement sur lesquelles repose
# la configuration de l'image (voir étape 8C). Mieux vaut un build rouge qu'un wuzapi qui ignore en silence un réglage.
RUN for v in DB_USER DB_PASSWORD DB_NAME DB_HOST DB_PORT DB_SSLMODE \
             WUZAPI_ADMIN_TOKEN WUZAPI_GLOBAL_ENCRYPTION_KEY WUZAPI_GLOBAL_HMAC_KEY WUZAPI_ADDRESS WUZAPI_PORT; do \
      grep -rqF --include='*.go' --exclude='*_test.go' "\"$v\"" . \
        || { echo "ERREUR : la variable $v est introuvable dans les sources de wuzapi ${WUZAPI_VERSION}" >&2; exit 1; }; \
    done \
    && test -d static

RUN go build -buildvcs=false -trimpath -ldflags="-s -w" -o /out/wuzapi .

# ---------- Étape 3 : image finale ----------
# Base Debian (celle de l'image .NET) et non Alpine : wuzapi est lié à la glibc (CGO), Alpine (musl) obligerait à recompiler
# wuzapi autrement et à adapter .NET ; l'image .NET « Debian » contient déjà libc, libstdc++, les certificats CA et tzdata.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# wuzapi : le binaire et ses fichiers statiques (pages /login, /dashboard, /api) côte à côte, comme dans l'image officielle
# (/app/wuzapi et /app/static). Dossier appartenant à root et NON modifiable par l'utilisateur d'exécution (USER ci-dessous) :
# si les variables DB_* manquaient, wuzapi essaierait de créer dbdata/ (SQLite) à côté de son exécutable (db.go) ; il échouera
# et s'arrêtera au lieu de retomber en silence sur une base SQLite perdue au prochain redémarrage.
# Le Dockerfile officiel de wuzapi ajoute aussi ffmpeg : non inclus (l'image ne contient que les deux programmes ; l'application n'envoie que du texte).
COPY --from=wuzapi-build /out/wuzapi /opt/wuzapi/wuzapi
COPY --from=wuzapi-build /src/static /opt/wuzapi/static

# Dossier de travail des médias de wuzapi : pour télécharger une image, un sticker ou un vocal, wuzapi crée /opt/wuzapi/files/user_<id>
# (sans lui : erreur 500 « could not create user directory »). Seul ce sous-dossier appartient à l'utilisateur d'exécution ; /opt/wuzapi
# reste à root. Le contenu est éphémère (disque de Render) : l'application stocke le fichier dans Supabase Storage puis n'en a plus besoin.
RUN mkdir -p /opt/wuzapi/files && chown -R $APP_UID:$APP_UID /opt/wuzapi/files && chmod 750 /opt/wuzapi/files

# Script de démarrage des deux processus (wuzapi puis l'application). Les fins de ligne sont forcées en LF (au cas où Git les aurait
# converties en CRLF sous Windows : le script ne démarrerait plus) et le script est rendu exécutable ; il appartient à root.
COPY docker/entrypoint.sh /usr/local/bin/entrypoint.sh
RUN sed -i 's/\r$//' /usr/local/bin/entrypoint.sh && chmod 755 /usr/local/bin/entrypoint.sh

# Production, ramasse-miettes « poste de travail » (le mode serveur consomme trop de mémoire pour 512 Mo).
# DOTNET_GCHeapHardLimit est une valeur HEXADÉCIMALE : C000000 = 192 Mo de tas géré au maximum. Render gratuit offre 512 Mo pour
# l'application ET wuzapi réunis : le tas est plafonné à 192 Mo (le .NET s'ajoute ~60 à 80 Mo de mémoire native), ce qui laisse environ
# 250 Mo à wuzapi et au système. Au-delà du plafond, le ramasse-miettes travaille plus au lieu que Render tue tout le conteneur.
# Modifiable sans reconstruire l'image : variable d'environnement DOTNET_GCHeapHardLimit sur Render.
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    DOTNET_GCHeapHardLimit=C000000

# wuzapi n'écoute que sur la boucle locale : jamais joignable de l'extérieur (Render n'expose que $PORT). Valeurs par défaut de wuzapi
# lues par son code (WUZAPI_ADDRESS, WUZAPI_PORT) ; ne jamais donner PORT=8080 à Render (collision avec wuzapi).
ENV WUZAPI_ADDRESS=127.0.0.1 \
    WUZAPI_PORT=8080

# Seul le port de l'application est annoncé : 8080 (wuzapi) reste interne.
EXPOSE 10000

# Utilisateur non root fourni par l'image (UID dans la variable APP_UID). Le port 10000 n'exige aucun privilège.
USER $APP_UID

# Point d'entrée : docker/entrypoint.sh lance wuzapi (127.0.0.1:8080), attend qu'il réponde, puis lance l'application sur $PORT
# (Render le définit ; 10000 par défaut) et construit ASPNETCORE_URLS, Wuzapi__BaseUrl et Wuzapi__WebhookUrl. Forme « exec » : le script
# est le processus principal (PID 1) et reçoit directement l'arrêt (SIGTERM) pour arrêter proprement les deux programmes.
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
