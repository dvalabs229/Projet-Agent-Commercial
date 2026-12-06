# 24Agent (code : Agent24)

Agent commercial conversationnel sur WhatsApp pour commerçants.
ASP.NET Core MVC (.NET 10) + EF Core/PostgreSQL (Supabase) + Identity + wuzapi + Claude Haiku 5.5 + SignalR.

## Démarrer dans un Codespace

1. Crée les secrets Codespaces `WUZAPI_ADMIN_TOKEN`, `WUZAPI_HMAC_KEY` (chaînes aléatoires longues)
   `ANTHROPIC_API_KEY` et `TRANSCRIPTION_API_KEY` (clé du fournisseur de transcription des vocaux, Groq par défaut)
   avant de créer le Codespace, ou saisis-les quand ils sont demandés. En développement avec le fournisseur Nvidia
   (`Llm:Fournisseur`), ajoute aussi `NVIDIA_API_KEY`.
   Ajoute aussi `ConnectionStrings__Defaut` : la chaîne de connexion PostgreSQL de Supabase (format Npgsql,
   `Host=...;Port=...;Database=...;Username=...;Password=...;SSL Mode=Require`). Sans elle, l'application refuse de démarrer.
   Un secret créé ou modifié n'est pris en compte qu'à la création du Codespace ou après son arrêt puis son redémarrage.
2. Lance wuzapi : `docker compose -f wuzapi/docker-compose.yml up -d`
3. Lance l'application : `dotnet run` (les migrations s'appliquent au démarrage, dans le schéma PostgreSQL `app`).
4. Ouvre le port 5119 : `/` (vitrine) et `/health` (doit afficher `{"statut":"ok"}`).
5. wuzapi tourne sur le port 8080.

L'application appelle wuzapi sur `http://localhost:8080`.
wuzapi appelle l'application (webhook) sur `http://host.docker.internal:5119`.

## Espace connecté

Chaque compte est lié à un commerce ; toutes les données sont filtrées sur ce commerce.

- **Accueil** : étapes de démarrage, chiffres du jour, quota, graphique des 24 dernières heures, activité récente.
- **Conversations** : liste et fil de discussion, recherche, envoi manuel, mode Auto / Humain par conversation.
- **Mon WhatsApp** : connexion par QR code, pause et reprise de l'agent, déconnexion.
- **Paramètres** : nom du commerce et fiche utilisée par l'agent.

## Message d'attente et « À traiter »

Quand l'agent ne peut pas répondre (demande de responsable, information absente de la fiche, agent en pause,
quota atteint), la conversation passe en « À traiter » et le client reçoit un message d'attente.
Il n'en reçoit pas un second avant `Escalade:DelaiMinimumSecondes`. Le commerçant reprend la main
ou laisse l'agent continuer depuis le fil de discussion.

## Conversation : vocaux, images, lots, rythme humain

- **Lots** : les messages d'une même rafale sont regroupés (`Rafales`) ; l'agent fait un seul appel au LLM et une seule réponse par lot.
- **Vocaux** : transcrits par une API compatible OpenAI (`Transcription`, secret `TRANSCRIPTION_API_KEY`) ; un vocal trop long n'est pas écouté.
- **Images et stickers** : transmis au LLM (4 au maximum par appel) ; dans l'historique, seule la mention est gardée.
- **Rythme humain** (`Humain`) : messages marqués lus, « en train d'écrire », réponse en une à trois bulles.
- **Langue** : l'agent répond dans la langue du client ; le message d'attente est bilingue (`Escalade:MessageAttente`).
- **Fichiers reçus** : stockés dans `App_Data/medias` (hors Git). Ce dossier est à sauvegarder avec la base PostgreSQL :
  sans lui, les vocaux et images déjà reçus ne s'affichent plus.

## Configuration (appsettings.json)

- `Quota:MessagesGratuits` : nombre de réponses de l'agent offertes (seules les réponses de l'agent comptent).
- `Escalade:MessageAttente` : texte du message d'attente.
- `Escalade:DelaiMinimumSecondes` : délai minimum entre deux messages d'attente dans une conversation (0 = aucun délai).
- `Contact:Email` : adresse d'aide affichée dans l'espace connecté.
- `Rafales` : `FenetreSecondes` (silence attendu avant de traiter), `AttenteMaximaleSecondes` (attente maximale depuis le premier message du lot), `AppelsLlmSimultanes`.
- `Transcription` : `BaseUrl`, `Modele`, `DureeMaxSecondes` (vocal plus long : non écouté), `DelaiSecondes`.
- `Medias` : bucket privé compatible S3 (Supabase Storage) : `Endpoint`, `Region`, `Bucket`, `TailleMaxOctets` (fichier plus gros : non enregistré).
  Les identifiants viennent des secrets `MEDIAS_ACCESS_KEY` et `MEDIAS_SECRET_KEY`. Étape 4A : le service est prêt, mais l'application
  écrit encore sur le disque jusqu'à l'étape 4B.
- `Humain` : `DelaiMinimumSecondes`, `MillisecondesParCaractere`, `DelaiMaximumSecondes` (temps de frappe par bulle), `NombreMaxBulles`.
- `Llm` : `Fournisseur`, `Modele`, `MaxTokens`, `NombreMessagesHistorique`, `NvidiaModele`.

## Temps réel (SignalR)

Le serveur envoie un petit événement au groupe du commerce (hub `/hubs/conversations`) ; le navigateur recharge
alors la partie concernée (HTML rendu par Razor) : Accueil, Conversations et Mon WhatsApp se mettent à jour
sans recharger la page. Le client SignalR (`wwwroot/lib/signalr/signalr.min.js`) est versionné avec le projet.
En production, le serveur web ou le proxy doit laisser passer les WebSockets ; sinon SignalR utilise de lui-même
une méthode plus lente.
