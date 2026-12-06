// Conversations en temps réel : le serveur envoie l'id de la conversation modifiée, on recharge le HTML
// de la liste (et du fil si c'est la conversation ouverte). La zone de saisie n'est jamais touchée.
(function () {
  var page = document.querySelector(".conv-page");
  var liste = document.querySelector("[data-liste]");
  if (!page || !liste || !window.demarrerTempsReel) return;

  var fil = document.querySelector("[data-fil-messages]");
  var ouverte = (page.dataset.conversationOuverte || "").toLowerCase(); // id (Guid) de la conversation ouverte, ou vide
  var minuterie = null;
  var filAFaire = false;
  var numListe = 0, numFil = 0;      // ignore une réponse arrivée après une plus récente
  var derniereListe = null, dernierFil = null; // évite de redessiner un contenu identique

  function lire(reponse) {
    return reponse.ok && !reponse.redirected ? reponse.text() : null;
  }

  function chargerListe() {
    var n = ++numListe;
    var url = "/Conversations/Liste" + (ouverte ? "?active=" + encodeURIComponent(ouverte) : "");
    return fetch(url, { credentials: "same-origin" }).then(lire).then(function (html) {
      if (html === null || n !== numListe || html === derniereListe) return;
      derniereListe = html;
      var nouvelle = new DOMParser().parseFromString(html, "text/html").querySelector("[data-liste]");
      if (!nouvelle) return;
      liste.innerHTML = nouvelle.innerHTML;
      if (window.filtrerConversations) window.filtrerConversations(); // garde la recherche en cours
    }).catch(function () {});
  }

  function chargerFil() {
    if (!fil || !ouverte) return Promise.resolve();
    var n = ++numFil;
    return fetch("/Conversations/Fil/" + encodeURIComponent(ouverte), { credentials: "same-origin" }).then(lire).then(function (html) {
      if (html === null || n !== numFil || html === dernierFil) return;
      dernierFil = html;
      var enBas = fil.scrollHeight - fil.scrollTop - fil.clientHeight < 40; // lecteur resté tout en bas ?
      var position = fil.scrollTop;
      fil.innerHTML = html;
      fil.scrollTop = enBas ? fil.scrollHeight : position;
    }).catch(function () {});
  }

  function rattraper() {
    chargerListe();
    chargerFil();
  }

  // Regroupe les rafales : un seul rechargement 300 ms après le dernier événement.
  function surConversationMiseAJour(idConversation) {
    if (ouverte && String(idConversation).toLowerCase() === ouverte) filAFaire = true;
    clearTimeout(minuterie);
    minuterie = setTimeout(function () {
      chargerListe();
      if (filAFaire) chargerFil();
      filAFaire = false;
    }, 300);
  }

  window.demarrerTempsReel({ ConversationMiseAJour: surConversationMiseAJour }, rattraper);
})();
