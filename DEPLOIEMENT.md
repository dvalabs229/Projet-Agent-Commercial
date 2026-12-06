# Déploiement de test : Supabase + GitHub + Render

Pas à pas court, pour un premier déploiement de **test** (offres gratuites). Architecture et liste complète des variables : [README.md](README.md).

## 1. Supabase

1. Crée un projet, région **Frankfurt (eu-central-1)** (la plus proche du service Render). Choisis et note le mot de passe de la base.
2. **Connect** → onglet *Session pooler* : note l'hôte, le port (`5432`) et l'utilisateur (`postgres.<référence-du-projet>`).
   Utilise le *Session pooler* (compatible IPv4) et non la connexion directe ni le mode transaction (port 6543).
3. **Storage** : crée un bucket **privé** nommé `medias`. Dans *S3 Connection*, note l'adresse (*endpoint*) et la région, puis crée une clé d'accès
   (*New access key*) : note l'identifiant et la clé secrète tout de suite (elle n'est affichée qu'une fois).
4. Génère trois chaînes aléatoires (à garder dans ton gestionnaire de mots de passe) :
   ```bash
   openssl rand -hex 32   # WUZAPI_ADMIN_TOKEN
   openssl rand -hex 32   # WUZAPI_HMAC_KEY
   openssl rand -hex 16   # WUZAPI_GLOBAL_ENCRYPTION_KEY
   ```
5. Crée aussi les clés d'API : Nvidia (`NVIDIA_API_KEY`) et Groq (`TRANSCRIPTION_API_KEY`).

## 2. GitHub

1. Crée un dépôt **privé** et pousse le projet sur la branche `main` (`render.yaml` à la racine).
2. Vérifie qu'aucun secret n'est versionné : pas de `.env`, pas de valeur dans `appsettings*.json` (`git grep -i "password\|apikey\|secret"`).
3. Garde `docker/entrypoint.sh` en fins de ligne LF (le fichier `.gitattributes` s'en charge) et exécutable
   (`git update-index --chmod=+x docker/entrypoint.sh`).

## 3. Render

1. Tableau de bord → **New** → **Blueprint** → choisis le dépôt. Render lit `render.yaml` : un service web `agent24`, Docker, offre *Free*, Francfort.
2. Render demande les valeurs des variables « sync: false » : renseigne-les (liste et origine dans le README). Ne saisis ni `PORT` ni les variables `Wuzapi__*`.
   - `ConnectionStrings__Defaut` : `Host=<hôte>;Port=5432;Database=postgres;Username=<utilisateur>;Password=<mot de passe>;SSL Mode=Require`
   - `WUZAPI_ADMIN_TOKEN`, `WUZAPI_HMAC_KEY` : les valeurs générées à l'étape 1 (une seule valeur chacune, pour wuzapi et l'application).
3. Lance le déploiement. Le premier build prend plusieurs minutes (compilation de wuzapi puis de l'application). Suis les journaux : tu dois voir
   `wuzapi répond`, puis `Now listening on: http://0.0.0.0:10000`. Render passe le service en *Live* quand `/health` répond.
4. Note l'adresse du service : `https://agent24.onrender.com` (ou celle que Render a attribuée).

## 4. UptimeRobot

Crée un moniteur **HTTP(s)** sur `https://<ton-service>.onrender.com/health/db`, intervalle **5 minutes**. Il sert à deux choses :

- garder le service éveillé (Render l'endort après 15 minutes sans trafic, et un service endormi ne reçoit aucun message WhatsApp) ;
- garder le projet Supabase actif (voir plus bas) et t'avertir par e-mail si la base ne répond plus (réponse 503).

## 5. Recette

Dans l'ordre :

1. `/health` → `{"statut":"ok"}` ; `/health/db` → `{"statut":"ok","base":"ok"}`.
2. Ouvre `/` (vitrine), crée un compte, connecte-toi, remplis la fiche du commerce.
3. **Mon WhatsApp** : scanne le QR code avec le téléphone du commerce. L'état passe à « connecté » sans recharger la page.
4. Depuis **un autre numéro**, écris au commerce : l'agent répond, la conversation apparaît en temps réel.
5. Envoie un **vocal** et une **image** : transcription, réponse, et fichier visible dans la conversation (et présent dans le bucket `medias`).
6. Demande un responsable : la conversation passe en « À traiter » et le message d'attente part.
7. **Redémarre** le service (depuis le tableau de bord du service) : après une à deux minutes, la session WhatsApp doit revenir **sans** nouveau QR code,
   les conversations et les comptes doivent être intacts, et tu ne dois pas être déconnecté.
8. Relis les journaux : aucune clé, aucun jeton, aucun mot de passe.

## Changer un secret

- **Sur Render** : service → **Environment** → modifie la valeur → enregistre. Render relance le service avec les nouvelles valeurs
  (le conteneur est recréé ; une reconstruction de l'image n'est pas nécessaire).
- Les variables « sync: false » de `render.yaml` ne sont demandées qu'à la **création** du Blueprint : ensuite Render les ignore. Pour changer ou
  **ajouter** une variable plus tard (par exemple `ANTHROPIC_API_KEY`), fais-le dans le tableau de bord ; ne mets jamais de secret dans `render.yaml`.
- `WUZAPI_ADMIN_TOKEN` et `WUZAPI_HMAC_KEY` : une seule valeur à changer, lue par les deux programmes. La clé HMAC de chaque commerce est reposée
  au démarrage de l'application.
- Mot de passe de la base : il figure à **deux** endroits, `DB_PASSWORD` et `ConnectionStrings__Defaut` : change les deux.
- `WUZAPI_GLOBAL_ENCRYPTION_KEY` : ne la change pas après la mise en service.
- Une clé exposée par erreur (journal, capture d'écran, dépôt) : révoque-la chez son fournisseur et remplace-la tout de suite.
- **En développement** : modifie le secret Codespaces, puis arrête et redémarre le Codespace.

## Quand Render dépasse 750 heures

Render offre **750 heures gratuites par mois** à l'ensemble de ton espace de travail (pas par service). Un service gratuit consomme ses heures tant qu'il tourne ;
endormi, il n'en consomme pas. Avec UptimeRobot, le service ne dort jamais : 24 h × 31 jours = **744 heures**, ce qui tient dans les 750 h pour **un seul**
service gratuit, avec très peu de marge. Un second service gratuit dans le même espace de travail ferait dépasser.

Quand les heures sont épuisées, Render **suspend** tous tes services gratuits jusqu'au début du mois suivant, où le compteur repart à 750 :
le site est inaccessible, **plus aucun message WhatsApp n'est reçu**, et rien n'est perdu côté base. Pour reprendre avant, passe le service sur une offre payante.
Surveille la consommation dans Render → Billing → *Monthly Included Usage* (Render envoie aussi un e-mail avant la limite).

## Quand Supabase met le projet en pause

Supabase met en pause un projet gratuit qui montre **peu d'activité sur la base pendant 7 jours**, après un e-mail d'avertissement environ une semaine avant.
Un projet en pause : l'application et wuzapi n'ont plus de base, `/health/db` répond 503 (UptimeRobot t'écrit), la connexion et les messages ne marchent plus,
et Storage est indisponible aussi.

- **Parade** : le moniteur UptimeRobot sur `/health/db` ouvre une connexion à la base toutes les 5 minutes. Supabase ne garantit toutefois pas qu'un simple test
  de connexion compte comme activité (il parle d'« activité sur la base » suffisante, en général quelques requêtes par jour) : si tu reçois un e-mail d'avertissement,
  ouvre le projet dans le tableau de bord, et utilise l'application normalement (une connexion au site fait de vraies requêtes).
- **Reprise** : Supabase → ton projet → **Resume project**. Les données et réglages reviennent tels quels. Le délai pour restaurer un projet en pause est limité :
  ne le laisse pas traîner.
- Après la reprise, Render n'a rien à faire : l'application se rétablit d'elle-même ; si ce n'est pas le cas au bout de quelques minutes, redémarre le service.

## Quand Render redémarre le service

Cela arrive à chaque déploiement, quand le conteneur plante ou que l'un des deux processus s'arrête (le script le redémarre alors en entier), et Render peut aussi redémarrer
un service gratuit à tout moment.

- Render envoie SIGTERM : l'application puis wuzapi s'arrêtent proprement (30 secondes au plus), puis le conteneur repart. Compte une à deux minutes.
- **Ce qui est conservé** : comptes, conversations, fiche du commerce, session WhatsApp (dans Supabase), fichiers (dans Storage), clés de connexion.
  Personne n'est déconnecté, aucun QR code à rescanner. Les messages déjà enregistrés mais pas encore traités sont remis en file et traités au redémarrage.
- **Ce qui peut être perdu** : les messages reçus **pendant la coupure**. WhatsApp garde un moment les messages destinés à un appareil lié et les livre à la reconnexion
  de wuzapi, mais wuzapi peut envoyer ces événements à l'application **avant** qu'elle écoute encore (migrations et démarrage prennent quelques secondes) ;
  un événement qui n'arrive pas n'est jamais enregistré. Un client dont le message n'a pas reçu de réponse doit relancer. Après un redémarrage, jette un œil aux
  conversations des dernières minutes.
- **Un service endormi** (plus de 15 minutes sans trafic, sans UptimeRobot) ne reçoit rien du tout : il se réveille à la première requête HTTP (environ une minute) et
  wuzapi se reconnecte alors. C'est pourquoi UptimeRobot est indispensable.
- Pour limiter les coupures : déploie en dehors des heures d'activité du commerce, et regroupe les modifications.
