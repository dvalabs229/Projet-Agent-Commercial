// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// Bouton œil : data-afficher-mdp contient l'id du champ mot de passe à basculer.
document.addEventListener("click", function (e) {
  var bouton = e.target.closest("[data-afficher-mdp]");
  if (!bouton) return;
  var champ = document.getElementById(bouton.dataset.afficherMdp);
  if (!champ) return;
  var masque = champ.type === "password";
  champ.type = masque ? "text" : "password";
  bouton.setAttribute("aria-pressed", masque ? "true" : "false");
  bouton.setAttribute("aria-label", masque ? "Masquer le mot de passe" : "Afficher le mot de passe");
});

// Apparition douce au défilement : les éléments marqués data-reveler s'affichent quand ils entrent à l'écran.
(function () {
  var elements = document.querySelectorAll("[data-reveler]");
  if (!elements.length || !("IntersectionObserver" in window)) return;
  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;

  var observateur = new IntersectionObserver(function (entrees) {
    entrees.forEach(function (entree) {
      if (entree.isIntersecting) {
        entree.target.classList.add("visible");
        observateur.unobserve(entree.target);
      }
    });
  }, { threshold: 0.15 });

  elements.forEach(function (element) {
    element.classList.add("reveler");
    observateur.observe(element);
  });
})();

// Bouton d'envoi avec attribut data-chargement : affiche un spinner et bloque le double clic pendant l'envoi.
(function () {
  document.querySelectorAll("button[data-chargement]").forEach(function (bouton) {
    var formulaire = bouton.form;
    if (!formulaire) return;

    // Zone lue par les lecteurs d'écran (créée à l'avance pour être annoncée)
    var statut = document.createElement("span");
    statut.className = "visually-hidden";
    statut.setAttribute("role", "status");
    bouton.insertAdjacentElement("afterend", statut);

    var contenuInitial = bouton.innerHTML;

    formulaire.addEventListener("submit", function (e) {
      // On attend la fin de la validation : si elle a bloqué l'envoi, on ne fait rien.
      setTimeout(function () {
        if (e.defaultPrevented || bouton.disabled) return;
        var spinner = document.createElement("span");
        spinner.className = "spinner-border spinner-border-sm me-2";
        spinner.setAttribute("aria-hidden", "true");
        bouton.textContent = "";
        bouton.appendChild(spinner);
        bouton.appendChild(document.createTextNode(bouton.dataset.chargement));
        bouton.setAttribute("aria-busy", "true");
        bouton.disabled = true;
        statut.textContent = bouton.dataset.chargement;
      }, 0);
    });

    // Retour arrière du navigateur : on remet le bouton à son état normal.
    window.addEventListener("pageshow", function (ev) {
      if (!ev.persisted) return;
      bouton.innerHTML = contenuInitial;
      bouton.disabled = false;
      bouton.removeAttribute("aria-busy");
      statut.textContent = "";
    });
  });
})();

// Recherche instantanée dans la liste des conversations : filtre sur le nom du client, sans requête serveur.
// filtrerConversations est aussi rappelée après chaque mise à jour de la liste (conversations-live.js).
(function () {
  var champ = document.querySelector("[data-recherche-conversations]");
  if (!champ) return;

  function normaliser(texte) {
    return texte.toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g, "");
  }

  window.filtrerConversations = function () {
    var recherche = normaliser(champ.value.trim());
    document.querySelectorAll("[data-conv-nom]").forEach(function (ligne) {
      var absent = recherche !== "" && normaliser(ligne.dataset.convNom).indexOf(recherche) === -1;
      ligne.classList.toggle("d-none", absent);
    });
  };

  champ.addEventListener("input", window.filtrerConversations);
})();

// Fil de discussion : défilement jusqu'au dernier message.
(function () {
  var fil = document.querySelector("[data-fil-messages]");
  if (fil) fil.scrollTop = fil.scrollHeight;
})();

// Zone de saisie : le champ grandit avec le texte ; Entrée envoie, Maj+Entrée fait un retour à la ligne.
(function () {
  var champ = document.querySelector("[data-saisie-message]");
  if (!champ) return;

  function ajuster() {
    champ.style.height = "auto";
    champ.style.height = (champ.scrollHeight + champ.offsetHeight - champ.clientHeight) + "px";
  }

  champ.addEventListener("input", ajuster);
  champ.addEventListener("keydown", function (e) {
    if (e.key !== "Enter" || e.shiftKey || e.isComposing) return;
    e.preventDefault();
    champ.form.requestSubmit();
  });
  ajuster();
})();
