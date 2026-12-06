# 24Agent (Agent24) : image de l'application seule (wuzapi sera ajouté dans le même conteneur aux étapes 8B et 8C).

# ---------- Étape 1 : compilation ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restauration des paquets seule, dans sa propre couche : elle n'est refaite que si Agent24.csproj change.
COPY Agent24.csproj ./
RUN dotnet restore Agent24.csproj

# Le reste du code (bin et obj sont exclus par .dockerignore : ils ne viennent pas écraser la restauration ci-dessus).
COPY . .
RUN dotnet publish Agent24.csproj -c Release -o /app/publish --no-restore

# ---------- Étape 2 : image finale ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Production, ramasse-miettes « poste de travail » (le mode serveur consomme trop de mémoire pour 512 Mo).
# DOTNET_GCHeapHardLimit est une valeur HEXADÉCIMALE : C000000 = 192 Mo de tas géré au maximum. Render gratuit offre 512 Mo pour
# l'application ET wuzapi réunis : le tas est plafonné à 192 Mo (le .NET s'ajoute ~60 à 80 Mo de mémoire native), ce qui laisse environ
# 250 Mo à wuzapi et au système. Au-delà du plafond, le ramasse-miettes travaille plus au lieu que Render tue tout le conteneur.
# Modifiable sans reconstruire l'image : variable d'environnement DOTNET_GCHeapHardLimit sur Render.
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    DOTNET_GCHeapHardLimit=C000000

EXPOSE 10000

# Utilisateur non root fourni par l'image (UID dans la variable APP_UID). Le port 10000 n'exige aucun privilège.
USER $APP_UID

# ASPNETCORE_URLS est construit au démarrage à partir de PORT (Render le définit ; 10000 par défaut). « exec » : dotnet devient
# le processus principal et reçoit directement l'arrêt (SIGTERM). Ce CMD sera remplacé par le script de démarrage à l'étape 8C.
CMD ["sh", "-c", "export ASPNETCORE_URLS=http://0.0.0.0:${PORT:-10000}; exec dotnet Agent24.dll"]
