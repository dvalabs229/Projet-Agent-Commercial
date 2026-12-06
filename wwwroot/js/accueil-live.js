// Tableau de bord en temps réel : à chaque événement du serveur (message, réponse, état WhatsApp, pause),
// le contenu (HTML rendu par Razor) est rechargé. Il l'est aussi chaque minute : le graphique avance d'une heure.
(function () {
  var contenu = document.getElementById("accueilContenu");
  if (!contenu || !window.demarrerTempsReel) return;

  var minuterie = null;
  var numero = 0;          // ignore une réponse arrivée après une plus récente
  var dernierHtml = null;  // évite de redessiner un contenu identique

  function charger() {
    var n = ++numero;
    return fetch("/Home/Contenu", { credentials: "same-origin" })
      .then(function (reponse) { return reponse.ok && !reponse.redirected ? reponse.text() : null; })
      .then(function (html) {
        if (html === null || n !== numero) return;
        if (html === dernierHtml) return;
        dernierHtml = html;
        contenu.classList.add("rafraichi"); // pas de nouvelle animation d'apparition
        contenu.innerHTML = html;
      })
      .catch(function () {});
  }

  // Regroupe les rafales : un seul rechargement 300 ms après le dernier événement.
  function surMiseAJour() {
    clearTimeout(minuterie);
    minuterie = setTimeout(charger, 300);
  }

  window.demarrerTempsReel(
    { ConversationMiseAJour: surMiseAJour, WhatsappMisAJour: surMiseAJour },
    charger
  );
  setInterval(charger, 60000);
})();
