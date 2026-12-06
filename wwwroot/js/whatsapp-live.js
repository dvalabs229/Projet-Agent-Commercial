// Mon WhatsApp sans rechargement de la page : le contenu (HTML rendu par Razor) est rechargé
// à chaque événement du serveur, et toutes les 5 secondes tant que le QR code est affiché
// (le QR code est renouvelé régulièrement par WhatsApp).
(function () {
  var contenu = document.getElementById("waContenu");
  if (!contenu || !window.demarrerTempsReel) return;

  var demandeQr = new URLSearchParams(location.search).get("qr") === "1";
  var minuterie = null, delai = null;
  var numero = 0;          // ignore une réponse arrivée après une plus récente
  var dernierHtml = null;  // évite de redessiner (et de faire clignoter) un contenu identique

  function ecran() {
    var repere = contenu.querySelector("[data-wa-ecran]");
    return repere ? repere.dataset.waEcran : "";
  }

  // Tant que le QR code est affiché, on le rafraîchit.
  function planifier() {
    clearTimeout(delai);
    if (ecran() === "qr") delai = setTimeout(charger, 5000);
  }

  function charger() {
    var n = ++numero;
    return fetch("/Whatsapp/Contenu?qr=" + (demandeQr ? 1 : 0), { credentials: "same-origin" })
      .then(function (reponse) { return reponse.ok && !reponse.redirected ? reponse.text() : null; })
      .then(function (html) {
        if (html === null || n !== numero || html === dernierHtml) return;
        dernierHtml = html;
        contenu.innerHTML = html;

        // Numéro lié : on n'est plus sur l'écran QR, l'adresse perd ?qr=1.
        if (ecran() === "connecte" && demandeQr) {
          demandeQr = false;
          history.replaceState(null, "", "/Whatsapp");
        }
      })
      .catch(function () {})
      .then(planifier);
  }

  // « Connecter mon WhatsApp », « Actualiser », « Réessayer » : même résultat que le lien, sans recharger la page.
  contenu.addEventListener("click", function (e) {
    var lien = e.target.closest("a[data-wa-lien]");
    if (!lien) return;
    e.preventDefault();

    var adresse = new URL(lien.href, location.href);
    demandeQr = adresse.searchParams.get("qr") === "1";
    history.replaceState(null, "", adresse.pathname + adresse.search);

    lien.classList.add("disabled"); // évite le double clic pendant la préparation
    lien.setAttribute("aria-disabled", "true");
    dernierHtml = null;
    charger();
  });

  // Événement du serveur (connexion, déconnexion, pause, nouveau QR code) : rechargement après 300 ms.
  function surMiseAJour() {
    clearTimeout(minuterie);
    minuterie = setTimeout(charger, 300);
  }

  window.demarrerTempsReel({ WhatsappMisAJour: surMiseAJour }, charger);
  planifier();
})();
