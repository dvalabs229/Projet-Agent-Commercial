// Conversations en temps réel : le serveur envoie l'id de la conversation modifiée, on recharge le HTML
// de la liste (et du fil si c'est la conversation ouverte). La zone de saisie n'est jamais touchée.
// Média introuvable dans le stockage (la route Media répond 404) : la liste des messages ne contacte pas le bucket,
// c'est donc ici que l'on remplace le lecteur audio ou l'image cassés par « Fichier indisponible ».
// L'événement « error » ne remonte pas : on l'écoute en phase de capture, ce qui couvre aussi le fil rechargé par le temps réel.
document.addEventListener("error", function (e) {
  var el = e.target;
  if (!el || !el.classList || !el.closest || !el.closest("[data-fil-messages], .conv-msg")) return;

  var cible = null;
  if (el.classList.contains("conv-audio")) cible = el.closest(".conv-media-ligne");
  else if (el.classList.contains("conv-image")) cible = el.closest("a") || el;
  else if (el.classList.contains("conv-sticker")) cible = el;
  if (!cible || !cible.parentNode) return;

  var indispo = document.createElement("span");
  indispo.className = "conv-indispo";
  indispo.textContent = "Fichier indisponible";

  if (el.classList.contains("conv-sticker")) {
    var bulle = document.createElement("div");
    bulle.className = "conv-bulle conv-bulle-media";
    bulle.appendChild(indispo);
    cible.replaceWith(bulle);
  } else {
    cible.replaceWith(indispo);
  }
}, true);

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
