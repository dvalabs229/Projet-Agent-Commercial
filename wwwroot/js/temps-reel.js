// Connexion SignalR commune aux pages Conversations et Mon WhatsApp.
// evenements : { NomEvenement: fonction } ; apresReconnexion : appelée quand la connexion revient (rattrapage).
// Reconnexion automatique ; si la connexion est fermée pour de bon, nouvelle tentative toutes les 10 secondes.
window.demarrerTempsReel = function (evenements, apresReconnexion) {
  if (!window.signalR) return;

  var connexion = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/conversations")
    .withAutomaticReconnect()
    .build();

  Object.keys(evenements).forEach(function (nom) {
    connexion.on(nom, evenements[nom]);
  });

  var aEchoue = false;

  function demarrer() {
    connexion.start().then(function () {
      // Premier démarrage réussi : rien à rattraper. Après un échec, si.
      if (aEchoue) { aEchoue = false; apresReconnexion(); }
    }).catch(function () {
      aEchoue = true;
      setTimeout(demarrer, 10000);
    });
  }

  connexion.onreconnected(function () { apresReconnexion(); });
  connexion.onclose(function () { aEchoue = true; setTimeout(demarrer, 10000); });

  demarrer();
};
