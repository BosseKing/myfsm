# Tests manuels — myFsm

Tout se teste dans l'application web : **http://localhost:3000**. Ce guide liste, pour chaque fonctionnalité,
quoi faire et ce qui doit se passer.

**E-mails :** avec les lignes `SMTP_*` Gmail du `.env`, les codes et invitations arrivent dans la **vraie
boîte** du destinataire (pensez aux spams). Sans elles, rien ne sort : tout arrive dans Mailpit
(http://localhost:8025). Ci-dessous, « boîte mail » désigne l'une ou l'autre.

> **Règle :** chaque nouvelle étape du projet ajoute ici ses scénarios (et ses pages dans `web/`) avant la fusion.

Dernière mise à jour : module **Ressources** (cours, résumés, TD/TP, examens partagés par matière ; dépôt depuis le téléphone, recherche, signalements, modération).

---

## Démarrer

```powershell
docker compose up -d --build
```

Puis ouvrir http://localhost:3000.

Optionnel, pour repartir d'une base propre avec des comptes prêts à l'emploi (le seed lit les e-mails dans
Mailpit : commenter d'abord les lignes `SMTP_*` du `.env` et relancer `docker compose up -d`, puis les
remettre après) :

```powershell
powershell -ExecutionPolicy Bypass -File scripts/reset-local.ps1          # base, Redis et Mailpit vidés
powershell -ExecutionPolicy Bypass -File scripts/seed-test-accounts.ps1   # classes, comptes de test, ressources, annonces
```

Relancer le seed **remet chaque compte de test dans l'état du tableau ci-dessous**, quoi qu'on ait fait pendant les tests :
réactivé ou suspendu, vérifié ou non, rôle, suspension de publication levée, visible dans les recherches, confidentialité
par défaut, blocages, demandes et connexions du seed. Il ne peut pas forcer un changement de classe (1 par mois) ni un
mot de passe modifié : il le signale, et `reset-local.ps1` repart alors de zéro. En local, **seul Mailpit** reçoit les
e-mails (http://localhost:8025) : le seed et les tests refusent de s'exécuter si `.env` configure un autre SMTP.

| Compte | E-mail | Mot de passe |
|---|---|---|
| Admin | `admin@fsmhub.local` | après le seed : `Admin-test-123` (sans seed : `BOOTSTRAP_ADMIN_PASSWORD` du `.env`) |
| Enseignant (pilote du Classroom) | `enseignant@example.com` | `Test-1234` |
| Co-enseignant du cours « Électronique analogique » | `enseignant2@example.com` | `Test-1234` |
| Délégué (LEEA1ATD1TP1) | `delegue@example.com` | `Test-1234` |
| Étudiant vérifié (LEEA1ATD1TP1) | `etudiant.verifie@example.com` | `Test-1234` |
| Étudiant non vérifié (LEEA1ATD1TP1) | `etudiant.nonverifie@example.com` | `Test-1234` |
| Étudiant d'une autre classe (LEEA1ATD1TP2), non vérifié | `etudiant.autreclasse@example.com` | `Test-1234` |
| Délégué d'une autre filière (MPSD1-pinfo) | `delegue2@example.com` | `Test-1234` |
| Étudiant vérifié TD 2 (LEEA1ATD2TP3), responsable du Club Théâtre | `etudiant.td2@example.com` | `Test-1234` |
| Étudiant vérifié MPSD (demande de club en attente) | `etudiant.mpsd@example.com` | `Test-1234` |
| Responsable du Club Robotique | `club.responsable@example.com` | `Test-1234` |
| Administrateur du Club Robotique | `club.admin@example.com` | `Test-1234` |
| Rédacteur du Club Robotique | `club.redacteur@example.com` | `Test-1234` |
| Invité dans le groupe secret « Projet tutoré L1 » | `etudiant.invite@example.com` | `Test-1234` |
| Compte suspendu (connexion refusée) | `etudiant.suspendu@example.com` | `Test-1234` |

**Qui voit quoi ?** Admin : espace d'administration (tableau de bord). Enseignant : tableau de bord (annonces,
ressources). Délégué : fil + bloc « Ma classe ». Étudiant vérifié : fil complet. Non vérifié : écran « Vérifie ton
compte » à la place du fil, des ressources, des clubs et des groupes.

Le seed dépose aussi des **ressources** en LEEA 1re année (dès que l'emploi du temps est récupéré) : un résumé
PDF et un TD en photo (étudiant vérifié), un examen anonyme, un support de cours de l'**enseignant** (badge
Enseignant), et une ressource **signalée 3 fois** (masquée, dans la file de modération du délégué).

Et des **annonces** : une annonce de l'admin pour toute la fac et une annonce d'examen de l'enseignant (LEEA 1,
avec pièce jointe), toutes deux épinglées ; une annonce pour le TD 2 seulement ; la réunion du délégué pour sa classe
(signalée une fois : file admin) ; des commentaires, dont un **signalé 3 fois** (masqué, file du délégué).

Et des **clubs et groupes** : Club Robotique FSM (responsable, administrateur, rédacteur, membres, abonnés, vidéo
YouTube, événement), Club Théâtre (publication avec image), Club Astronomie (demande en attente pour l'admin),
groupe visible « Révisions Analyse 1 » (une demande en attente, une publication signalée) et groupe secret « Projet
tutoré L1 » (une invitation en attente).

Sans le seed, la base ne contient que l'admin initial et les classes déjà synchronisées : commencer par
**Admin → Synchro → Synchroniser depuis EduPage** si la liste des classes est vide.

---

## Design (toutes les pages)

✅ Style jeune et coloré mais organisé : fond gris-lavande clair (noir en mode sombre du téléphone), cartes
arrondies, violet pour les actions et l'onglet actif, et des couleurs **à rôle fixe** : Cours = violet, TD =
corail, TP = vert menthe, autre = bleu (même code partout, légende sous la grille de la semaine). Titres en
Bricolage Grotesque, texte en Inter. Organisation façon réseau social (détail en section 15) : sur téléphone, barre
d'onglets en bas (Accueil, Emploi du temps, Ressources, Clubs, Profil) ; sur ordinateur, onglets en haut et menu
**Moi ▾**. L'administration garde son interface à part (menu latéral).

## 0. Page d'accueil

1. Ouvrir http://localhost:3000 sans être connecté → ✅ redirection vers **/accueil** : titre « Le réseau des étudiants de la FSM. », téléphone avec l'application, nombre réel de classes et de filières, rubriques **Déjà disponible** et **Bientôt** (fil de la fac, clubs et événements, messages, salles libres : marquées « Bientôt »), boutons **Créer mon compte** / **Connexion**.
2. Tester en mode sombre (thème du système) et en vue mobile → ✅ captures lisibles, aucun défilement
   horizontal.
3. Sur les pages Connexion / Inscription, cliquer sur le logo → ✅ retour à l'accueil.
4. Une fois connecté, ouvrir /accueil → ✅ bouton **Mon espace** à la place de Connexion / Inscription.
5. **Logo de la faculté** (`FSM_BRANDING_ENABLED`, `false` par défaut) : désactivé → ✅ aucun logo de la FSM nulle
   part, seulement myFsm, et la mention « Projet étudiant, non officiel » sur l'accueil (en haut et en pied de page),
   la connexion et l'inscription. Mettre `FSM_BRANDING_ENABLED=true` dans `.env` puis `docker compose up -d api` →
   ✅ le logo de la faculté apparaît à ces endroits et en bas des menus « Moi » et **Menu** (mobile). À n'activer
   qu'avec l'accord de la faculté.

## 1. Admin initial (base remise à zéro, sans seed)

1. Se connecter avec `admin@fsmhub.local` et le mot de passe `BOOTSTRAP_ADMIN_PASSWORD`.
2. ✅ L'application affiche d'office **Changer de mot de passe** (aucune autre page accessible).
3. Choisir un nouveau mot de passe → ✅ retour au profil, menu Comptes / Invitations / Synchro visible.

## 2. Inscription

1. Se déconnecter → **Créer un compte étudiant**.
2. Saisir une adresse `…@fsm.u-monastir.tn` comme e-mail → ✅ avertissement, bouton désactivé.
3. Ouvrir la liste **Filière** → ✅ noms complets (ex : « Licence Électronique, Électrotechnique et
   Automatique (LEEA) »), regroupés en Cycle préparatoire / Licences / Mastères professionnels / Mastères de
   recherche.
   Choisir la classe en cascade : **Filière → Niveau → TD / section → TP** (les niveaux sans choix sont
   sélectionnés d'office ; MPSD propose les parcours *info* / *maths*) → ✅ la classe choisie s'affiche en bleu.
4. Mots de passe différents → ✅ message sous le champ, bouton désactivé.
5. Valider → ✅ connecté directement, profil avec le bandeau **Compte non vérifié**.
6. Se déconnecter, se réinscrire avec le même e-mail → ✅ « Un compte existe déjà avec cette adresse e-mail. »

## 3. Vérification de l'adresse universitaire

1. Profil → **Vérifier mon compte** → saisir `prenom.nom` (le domaine est ajouté) → **Envoyer le code**.
2. ✅ Boîte mail universitaire : e-mail « votre code de vérification » (expéditeur myFsm) ; la page affiche l'heure d'expiration (15 min).
3. ✅ Le bouton **Renvoyer** affiche un compte à rebours de 60 s.
4. Saisir un mauvais code → ✅ « Code incorrect », essais restants : 4.
5. Saisir le bon code → ✅ retour au profil, « Compte vérifié », badge **Vérifié (adresse universitaire)**.

## 4. Connexion, session, déconnexion

1. Mauvais mot de passe → ✅ « E-mail ou mot de passe incorrect. » ; 5 échecs en 15 min → message de blocage.
2. Connexion avec l'adresse universitaire → ✅ refusée (on se connecte avec l'e-mail personnel).
3. Connexion valide puis **recharger la page (F5)** → ✅ toujours connecté (session recréée par le cookie).
4. Laisser l'onglet ouvert plus de 15 min puis naviguer → ✅ aucune déconnexion (token renouvelé tout seul).
5. **Se déconnecter** (menu avatar en haut à droite, ou Profil → Sécurité) → ✅ page de connexion ; F5 → ✅ toujours déconnecté.
6. Se connecter dans deux navigateurs, puis Profil → **Déconnecter tous mes appareils** → ✅ l'autre navigateur
   est renvoyé vers la connexion à sa prochaine action (au plus tard 15 min).

## 5. Mot de passe oublié

1. Connexion → **Mot de passe oublié ?** → e-mail personnel → ✅ écran de saisie du code ; boîte mail : code (1 h).
2. Avec une adresse inconnue → ✅ même écran, mais aucun e-mail (on ne révèle pas l'existence du compte).
3. Mauvais code → ✅ « Code invalide ou expiré. » ; bon code + nouveau mot de passe → ✅ connexion, message de succès.
4. Recommencer avec l'**adresse universitaire vérifiée** (attendre 60 s entre deux demandes) → ✅ le code arrive
   sur l'adresse universitaire.

## 6. Profil et changement de classe

1. **Paramètres** (menu Moi, ou http://localhost:3000/parametres) → **Changer de classe** → ✅ la classe actuelle est présélectionnée dans la cascade.
2. Choisir une autre classe → ✅ « Classe enregistrée », profil à jour (libre pendant 24 h après l'inscription,
   puis 1 fois / 30 jours : le bouton est alors remplacé par la date du prochain changement possible).
3. Profil → **Changer de mot de passe** → ✅ les autres appareils sont déconnectés.

## 7. Espace délégué (`delegue@example.com`)

1. ✅ Menu **Ma classe** visible (uniquement pour un délégué vérifié).
2. Onglet **À valider** → ✅ seuls les étudiants non vérifiés de LEEA1ATD1TP1 (pas « Autreclasse »).
3. **Valider** un étudiant → ✅ il disparaît de « À valider », badge **Vérifié (délégué)** dans « Tous ».
4. Un étudiant ouvre http://localhost:3000/delegue → ✅ renvoyé vers son profil.
5. Le délégué change de classe → ✅ il repasse étudiant (le menu Ma classe disparaît).

## 8. Espace admin

**Comptes**
1. Recherche (nom, e-mail), filtres rôle / état / vérification / classe, pagination → ✅ liste filtrée.
2. **Valider** un étudiant non vérifié → ✅ badge Vérifié (administrateur).
3. **Nommer délégué** / **Retirer délégué** → ✅ badge de rôle mis à jour (effectif à la prochaine connexion
   de l'étudiant).
4. **Suspendre** (confirmation) → ✅ badge Suspendu ; l'étudiant ne peut plus se connecter (« Ce compte est
   suspendu. ») ; **Réactiver** → ✅ il peut se reconnecter. Pas de bouton Suspendre sur son propre compte.
5. ⋯ **Retirer la vérification** (validation faite par erreur) → ✅ badge Non vérifié ; un délégué redevient étudiant ;
   ses sessions sont fermées et, à la reconnexion, il retrouve l'accès limité. **Valider** le remet comme avant.

**Invitations**
1. Inviter un enseignant (e-mail personnel) → ✅ « Invitation envoyée », il apparaît dans « En attente d'activation ».
2. Boîte mail de l'invité : ouvrir le lien **Activer mon compte** → ✅ page « Choisir mon mot de passe » → activer → connexion
   possible, rôle Enseignant.
3. **Renvoyer** une invitation → ✅ nouveau lien ; l'ancien affiche « Lien d'invitation invalide ou expiré. »

**Synchro**
1. **Synchroniser depuis EduPage** (jusqu'à 1 min) → ✅ détail : classes reçues (≈ 199), créées, réactivées…
   Si EduPage est lent ou injoignable → ✅ message clair, rien n'est modifié.
2. ✅ « Dernière synchronisation », « Dernière réussie » et l'**historique** sont à jour.
3. Inscription → ✅ la cascade montre MPSD avec les parcours info / maths, et pas de classe RECHERCHE.
4. **Démarrer une nouvelle année** (confirmation) → ✅ nombre d'étudiants concernés. Un étudiant qui se
   connecte arrive d'office sur **Choisissez votre classe** ; après confirmation, il retrouve l'application.

## 9. Mobile et PWA

1. Ouvrir http://localhost:3000 sur un téléphone du même réseau (http://IP-du-PC:3000) ou en mode
   responsive du navigateur (F12 → icône téléphone) → ✅ navigation en barre du bas, formulaires lisibles,
   aucun défilement horizontal.
2. Chrome / Edge : icône **Installer l'application** dans la barre d'adresse → ✅ myFsm s'ouvre dans sa
   propre fenêtre, avec son icône.

## 10. Redis en panne (fail-open)

1. `docker compose stop redis` → ✅ connexion et navigation fonctionnent toujours.
2. `docker compose start redis`.

---

## 11. Emploi du temps par classe

**Toujours disponible :** dès que la base ne contient aucun emploi du temps (démarrage, base neuve, remise à
zéro), l'API le récupère **tout de suite** sur EduPage, puis réessaie seule (30 s, 1 min, 2 min… jusqu'à 15 min).
Une visite d'étudiant peut déclencher un essai, **au plus un toutes les 5 minutes**. Après **24 h d'échecs
d'affilée**, les essais automatiques s'arrêtent (log d'erreur) jusqu'à la synchro nocturne ou un clic admin ;
Admin → Synchro affiche alors « Récupération automatique arrêtée » avec le nombre d'échecs et la dernière erreur.
Une fois récupéré, l'emploi du temps reste en base même si EduPage tombe.

1. Remettre la base à zéro (`scripts/reset-local.ps1`) puis ouvrir l'application en étudiant aussitôt → ✅ au
   pire quelques secondes « Récupération de l'emploi du temps… », puis la page se remplit **toute seule**, sans
   recharger. Jamais « reviens demain ». Admin → Synchro → carte **Emploi du temps** : « En vigueur », validité
   13/09/2026 → 31/12/2026, environ 2 100 séances, 199 classes, semaine en cours A ou B.
   (Si EduPage ne répond pas : « EduPage ne répond pas pour le moment », nouvel essai automatique.)
2. **Accueil** (page d'accueil après connexion), avec un étudiant **non vérifié** (inscription en
   LSI1ATD3TP6 par exemple) → ✅ bandeau « Accès limité », mais l'emploi du temps s'affiche :
   - pendant un cours : grande carte violette **En cours · fin dans …** avec barre de progression ; la carte du
     cours est entourée dans la liste ;
   - entre deux cours : **Prochain cours · dans …** ;
   - les cours passés sont atténués ; après le dernier cours : « Plus de cours aujourd'hui » + le prochain cours ;
   - dimanche ou jour sans cours : « Pas de cours aujourd'hui » + le prochain cours (même la semaine suivante).
3. Chaque séance montre l'horaire (aligné à gauche), une carte teintée selon le type (**Cours / TD / TP**), la matière, la salle, le
   nom de l'enseignant tel qu'affiché sur EduPage, et si besoin **Commun à N classes**, **Semaine A/B seulement**,
   **Groupe 1 / 2**.
4. **Emploi du temps** (onglet) → ✅ choix de la vue **Jour / Colonnes / Lignes / Liste**, mémorisé sur
   l'appareil (par défaut : Jour sur téléphone, Colonnes sur ordinateur). Badge **Semaine A / B**.
   - **Jour** : bande des 6 jours (points = nombre de cours), ouverte sur aujourd'hui ; **glisser** à gauche /
     à droite change de jour. Titre « Jeudi 19 novembre · 4 cours · 08:30 – 17:00 », cartes au fond teinté selon le
     type (Cours violet, TD corail, TP vert, autre bleu), **jamais de bordure colorée**, **Pause · 15 min** entre
     deux cours remplacé par les **créneaux sans cours avec leurs heures** (« 12:00 – 13:30 · Pas de cours »),
     ligne violette de **l'heure actuelle**, cours en cours entouré de violet avec « fin dans 25 min »
     et une barre de progression ; cours passés en texte gris (lisibles). Jour sans cours → « Pas de cours » et
     le **prochain cours**.
   - **Colonnes** : jours en colonnes, créneaux en lignes, **quadrillage** (lignes et colonnes entre les séances),
     nom de l'enseignant dans chaque carte (en entier au survol) ; colonne du jour teintée. Sur
     ordinateur, la grille **tient dans l'écran** (même en 1366 × 768) : pas de défilement de la page.
   - **Lignes** : jours en lignes, créneaux en colonnes.
   - **Liste** : toute la semaine, un bloc par jour (« Aujourd'hui » repéré).
   - Sur téléphone, les vues Colonnes et Lignes défilent horizontalement (heures / jours restent visibles).
   - L'**en-tête** (semaine, flèches, choix de la vue) reste en haut pendant le défilement, jusqu'en bas de la page ;
     en vue Jour sur téléphone, la bande des jours reste aussi visible.
5. Flèches **‹ ›** : semaine précédente / suivante → ✅ les séances « Semaine A » / « Semaine B » alternent ;
   **Aujourd'hui** revient à la semaine en cours.
6. Aller jusqu'en janvier (ou ouvrir http://localhost:3000/emploi-du-temps?semaine=2027-02-01) → ✅ « Pas
   d'emploi du temps EduPage pour cette période (examens ou vacances) » + bouton **Aller à la dernière semaine**.
7. Sur ordinateur, vue **Colonnes** → ✅ cours de 2 créneaux sur deux lignes, aujourd'hui repéré, légende des
   couleurs en dessous. Vue **Jour** : la liste des jours passe à gauche.
8. Se connecter en **enseignant** ou **admin** → page Accueil : ✅ « L'emploi du temps enseignant arrivera
   bientôt » (jamais « choisis ta classe »).
9. Admin → Synchro → **Inverser les semaines A et B** → ✅ la semaine en cours change de lettre, et côté
   étudiant (après rechargement) le badge et les séances A/B s'inversent. Revenir avec **Revenir à l'alternance
   par défaut**.
10. Changer de classe (Profil → Changer de classe) → ✅ la page Accueil montre les cours de la nouvelle classe.

Garde-fou (import EduPage vide ou avec moins de la moitié des séances) : impossible à provoquer à la main
avec le vrai EduPage ; couvert par un test automatique. Si cela arrive, Admin → Synchro affiche un bandeau
**Import bloqué par le garde-fou** avec les séances avant / après et un bouton **Appliquer quand même**.

## 12. Ressources (onglet **Ressources**)

Réservé aux comptes **vérifiés**. Pas de couleur par type : Cours, TD, Examen… sont des libellés gris ; seul le
filtre sélectionné est en couleur.

1. `etudiant.nonverifie@example.com` → Ressources → ✅ « Les ressources sont réservées aux comptes vérifiés » +
   bouton **Vérifier mon compte**.
2. `etudiant.verifie@example.com` → Ressources → ✅ « LEEA · 1re année », les **matières de l'emploi du temps**
   (avec le nombre de ressources), « Ajoutées récemment ». **Changer** permet de parcourir une autre filière / un
   autre niveau (consultation libre).
3. Ouvrir une matière → ✅ filtres **Tout / Cours / Résumé / TD / TP / Examen / Corrigé / Autre** (le filtre
   choisi passe en couleur), tri **Récents / Plus téléchargés**. L'examen déposé anonymement affiche « Anonyme » ;
   le support de cours affiche le badge **Enseignant**.
4. Recherche : taper « resum » ou « chapitre » (sans accent, mot partiel) → ✅ résultats correspondants.
5. **Bibliothèque** : « Ajoutées récemment », les résultats de recherche et la page d'une matière → ✅ chaque ressource
   est une **feuille de document** (format A4, coin plié en haut à droite) : type en petites capitales grises
   (« EXAMEN · 2025 · PRINCIPALE »), titre écrit sur la page, lignes de texte suggérées, format en pied de page
   (« PDF · 3 p. », badge **Enseignant**) ; les feuilles sont posées sur une **étagère** (planche grise continue sous
   chaque rangée), avec la matière, l'auteur, la date et les téléchargements dessous. Survol → ✅ la feuille se
   soulève et son bord passe en couleur. Mobile → ✅ deux documents par rangée, rien ne déborde. Mode sombre → ✅
   feuilles et étagères lisibles. « Mes dépôts » et la modération gardent la liste en lignes (statut visible).
5. Ouvrir une ressource PDF → **Voir l'aperçu** → ✅ le PDF s'affiche dans la page ; une image aussi.
   **Télécharger** → ✅ le fichier s'enregistre avec un nom propre (« Matière - Titre.pdf ») ; le compteur
   augmente d'**une seule** fois par personne. (L'URL vient de `localhost:9000`, signée et valable 5 minutes.)
6. **Déposer depuis un téléphone** (ou mode responsive) : **Prendre une photo** / **Ajouter des photos** (2 ou 3
   photos), les **réordonner** avec les flèches, **Assembler en PDF et envoyer** → ✅ barre de progression puis
   « Fichier reçu : PDF de 3 pages » ; choisir la matière (liste issue de l'emploi du temps), le type (Examen ou
   Corrigé → année et session obligatoires), un titre, cocher **J'ai lu les règles** → **Publier** → ✅ page de la
   ressource, aperçu du PDF assemblé (une page par photo).
7. Doublon : déposer de nouveau **exactement le même fichier** → ✅ « Ce fichier est déjà publié » avec la
   ressource existante ; le publier dans la **même matière** → ✅ refusé avec un lien vers l'existante.
8. Formats : renommer un fichier texte en `.pdf` et le déposer → ✅ refusé (« Formats acceptés… »). Fichier de plus
   de 20 Mo → ✅ refusé.
9. Droits de dépôt : l'étudiant ne peut choisir que **sa filière**, à son niveau ou en dessous ; l'enseignant
   (`enseignant@example.com`) choisit librement la filière et le niveau.
10. **Mes dépôts** → ✅ statut de chaque dépôt (en ligne, masqué, retiré avec le motif) ; **Modifier** et
    **Supprimer** sur ses propres ressources.
11. **Signaler** une ressource (motif + précision) → ✅ « Merci, ton signalement a été transmis ». Après 3 comptes
    différents, elle disparaît des listes (masquée).
12. `delegue@example.com` → Ressources → **Modération** → ✅ la ressource signalée par le seed, avec les motifs,
    les commentaires et le **vrai déposant**. L'ouvrir → motif « Contenu protégé » + explication → **Retirer** →
    ✅ « Retirée par un modérateur », historique : masquage automatique puis retrait (qui, quand, pourquoi). Côté
    déposant, **Mes dépôts** affiche le motif. Redéposer le même fichier → ✅ refusé (contenu protégé).
13. Quota : au 21e dépôt de la journée → ✅ « Limite de 20 dépôts par jour atteinte » (testé automatiquement).

## 13. Annonces et fil d'actualité (onglet **Accueil**)

L'accueil est maintenant le **fil** : en haut le cours du moment (« En ce moment »), puis les annonces qui te
concernent et les nouvelles ressources de ta promo, par date. Pas de couleur par catégorie : Information, Examen,
Changement d'emploi du temps, Absence, Événement sont des libellés gris ; seul le filtre choisi est en couleur.

1. `etudiant.nonverifie@example.com` → Accueil → ✅ la carte « En ce moment », puis « Vérifie ton compte pour voir
   le fil » + bouton **Vérifier mon compte** (pas d'annonces).
2. `etudiant.verifie@example.com` → Accueil → ✅ **Épinglées** en haut : d'abord celle de l'**Administration**
   (« Fermeture… de la bibliothèque », Toute la fac), puis celle de l'**Enseignant** (examen, LEEA 1) ; en dessous,
   la réunion du **délégué** et « N nouvelles ressources en *matière* » (un seul bloc par matière et par jour, lien
   vers la matière). L'annonce « TD 2 : séance déplacée » n'apparaît **pas** (elle vise le TD 2, l'étudiant est en
   TD 1).
3. Pastille **Nouveau** : sur ce qui est arrivé depuis ta dernière visite (jamais sur tes propres publications).
   Aller sur Ressources pendant qu'un autre compte publie une annonce pour toi → ✅ un compteur apparaît sur l'onglet
   **Accueil** (mis à jour au retour sur l'onglet, sinon toutes les 2 minutes) ; revenir sur l'accueil → le compteur
   disparaît.
4. Filtres : **Annonces** → ✅ une rangée de catégories (Examen, Absence…) ; **Ressources** → seulement les blocs de
   ressources. Faire défiler : ✅ les annonces suivantes se chargent seules (20 par page).
5. Ouvrir l'annonce d'examen → ✅ texte mis en forme (gras, liste, lien cliquable qui s'ouvre dans un nouvel onglet),
   pièce jointe : **Aperçu** (PDF dans la page) et téléchargement, « Épinglée jusqu'au … ». Commentaires : ✅ le
   commentaire masqué par le seed apparaît comme « Commentaire masqué après des signalements » (texte caché) ;
   écrire un commentaire → il s'affiche ; **Supprimer** le sien. Un étudiant y apparaît « Prénom N. ».
6. **Signaler** l'annonce (motif + précision) → ✅ « Merci, ton signalement a été transmis à l'administration » ;
   l'annonce **reste visible** (pas de masquage automatique pour une annonce).
7. Publier (enseignant) : `enseignant@example.com` → Accueil → **Publier une annonce** → titre, texte avec les boutons
   **Gras / Liste / Lien** et l'onglet **Aperçu**, catégorie, cibles : choisir une **portée** (une filière, un niveau,
   une section, un groupe de TD, une classe) puis **Ajouter** (plusieurs cibles possibles ; « Toute la fac » n'est
   pas proposée), une pièce jointe, **Important** (épinglée jusqu'à une date, 30 jours au plus), date d'expiration
   facultative → **Publier** → ✅ page de l'annonce. Avec `etudiant.verifie@example.com`, vérifier qu'elle apparaît
   seulement si une cible contient sa classe (LEEA1ATD1TP1 : LEEA 1, section A, TD 1).
8. **Modifier** l'annonce (titre ou texte) → ✅ mention « modifiée » ; cliquer dessus → les **versions précédentes**.
   **Désactiver les commentaires** → ✅ côté étudiant « L'auteur a désactivé les commentaires ». **Supprimer** → ✅
   l'annonce disparaît pour tout le monde. Sous son annonce, l'auteur peut **supprimer** le commentaire d'un autre.
9. Publier (délégué) : `delegue@example.com` → Accueil → zone **Publier une annonce pour ta classe…** → ✅ cibles proposées : uniquement **sa
   classe**, **son TD**, **sa section** et **son niveau** (cases à cocher). Cocher **Important** sur une deuxième
   annonce alors qu'une première est déjà épinglée → ✅ message « Tu as déjà une annonce épinglée » (une seule à la
   fois pour un délégué).
10. Épinglées : au plus **3** en haut du fil, dans l'ordre Administration, Enseignant, Délégué, puis la plus récente ;
    les autres épinglées restent à leur place dans le fil.
11. Expiration : une annonce dont la date d'expiration est passée n'est plus dans le fil mais s'ouvre encore par son
    lien ; en bas du fil, **Voir les annonces expirées**.
12. Modération (`delegue@example.com` → Accueil → **Modération**, ou Ressources → Modération) → onglet
    **Commentaires** → ✅ le commentaire masqué par le seed (3 signalements), avec les motifs ; écrire une explication
    → **Retirer** → ✅ il quitte la file (trace : qui, quand, pourquoi) ; son auteur (`etudiant.verifie`) voit
    « Retiré par la modération : … ». **Rétablir** remet en ligne un commentaire masqué ; **Rejeter les signalements**
    classe un commentaire signalé encore visible. Un délégué d'un autre niveau (`delegue2`) ne le voit pas.
13. `admin@fsmhub.local` → Admin → **Modération** → onglet **Annonces** → ✅ la réunion du délégué signalée par le
    seed ; l'ouvrir → panneau **Modération** : **Retirer** (motif + explication obligatoire) ou **Classer sans
    suite**. Une fois retirée : ✅ invisible pour les étudiants ; le délégué voit « Retirée par l'administration »
    avec le motif dans **Mes annonces**.
14. Anti-spam : au 31e commentaire en une heure → ✅ « 30 commentaires par heure au plus » (même limite partout :
    réseau, clubs, annonces, cours ; testé automatiquement).

## 14. Clubs et groupes (onglet **Clubs**)

Réservé aux comptes vérifiés. Sous-onglets **Clubs** et **Groupes**. Les catégories (Sciences, Culture…) et les
types de groupe sont des libellés gris ; l'accent ne sert qu'aux actions principales et au filtre choisi.

**Clubs**

1. `etudiant.nonverifie@example.com` → Clubs → ✅ « Les clubs et les groupes sont réservés aux comptes vérifiés ».
2. `etudiant.verifie@example.com` → Clubs → ✅ **Mes clubs** (Robotique : badge Membre ; Théâtre : Abonné), puis
   l'annuaire avec recherche (« robot », sans accent) et filtres par catégorie. Le **Club Astronomie** (demande en
   attente) n'apparaît pas.
3. Ouvrir **Club Robotique FSM** → ✅ en-tête (abonnés, membres), onglets **Publications / Membres / À propos**.
   Publications : l'événement (date, lieu, « Ça m'intéresse » avec compteur, cliquer → le compteur change) et la
   vidéo YouTube : ✅ seulement une vignette ; le lecteur (youtube-nocookie.com) se charge **au clic**.
   Membres : ✅ l'équipe (responsable, administrateur, rédacteur) et les membres confirmés avec leur poste
   (Trésorière) ; la déclaration d'Ahmed (en attente) n'apparaît pas.
4. **Suivre / Abonné** et **Je suis membre** (avec un poste) sont indépendants : ne plus suivre ne retire pas
   l'appartenance. Profil → section **Clubs** : ✅ seules les participations **confirmées** apparaissent.
5. Créer un club : **Créer un club** → logo, nom, description, catégorie, contact → ✅ « en attente de validation »,
   invisible pour les autres. Essayer « club robotique fsm » → ✅ refusé (nom déjà pris, accents et majuscules
   ignorés).
6. `admin@fsmhub.local` → Administration → **Clubs et groupes** → ✅ la demande **Club Astronomie** : **Valider**
   (le club devient visible) ou **Refuser** avec un motif (le demandeur voit le motif dans « Mes demandes »).
   Sur un club actif : **Suspendre** (motif obligatoire, contenu masqué) puis **Réactiver** ; **Réattribuer le
   responsable** à un membre confirmé (motif obligatoire, tracé).
7. `club.responsable@example.com` → Club Robotique → **Gérer** → ✅ quota vidéo (« 0 Mo sur 5,0 Go »), onglets
   **Demandes** (déclaration d'Ahmed : Confirmer / Refuser), **Membres et rôles** (Rédacteur, Administrateur,
   **Passation**, Retirer), **Modération**, **Paramètres** (modifier, historique, supprimer).
   Sur la page du club, menu **⋯** → **Quitter le club** sans passation → ✅ « Transmets d'abord ton rôle de
   responsable ».
8. Publier (`club.redacteur@example.com` ou `club.admin@example.com`) : texte (gras, listes), jusqu'à 10 images,
   lien YouTube ou Facebook (un autre site → ✅ refusé), **Événement** (date, heure, lieu), **Vidéo** : un fichier de
   moins de 2 minutes → ✅ « Vidéo en cours de traitement » pour l'auteur, puis la publication apparaît quand la
   vidéo est prête (recompressée en 720p, vignette générée). Une vidéo de plus de 2 minutes → ✅ refusée avant
   l'envoi. Un simple membre ou un abonné ne voit pas le bouton de publication.

**Groupes**

9. `etudiant.verifie@example.com` → Groupes → ✅ **Mes groupes** (Révisions Analyse 1 en tant que créateur,
   Projet tutoré L1). **Trouver un groupe** : ✅ « Révisions Analyse 1 » apparaît, « Projet tutoré L1 » (secret)
   jamais.
10. `etudiant.mpsd@example.com` → ouvrir Révisions Analyse 1 → ✅ « Seuls les membres voient les publications » et
    « Demande envoyée ». `etudiant.verifie@example.com` → Gérer → **Demandes** → Confirmer.
11. Inviter : Gérer → **Inviter** → taper au moins 3 lettres d'un nom (ex. « Hamdi ») → ✅ nom et filière / niveau,
    jamais l'e-mail ; **Inviter** deux fois → ✅ « Déjà invité ». Profil → **Ne pas apparaître dans les recherches**
    → ✅ le compte n'est plus proposé.
12. `etudiant.invite@example.com` → Groupes → ✅ invitation à **Projet tutoré L1** : Accepter, Refuser, ou
    **Ignorer ce groupe** (plus aucune invitation de ce groupe).
13. Retirer un membre d'un groupe **secret** puis, avec ce compte, rouvrir l'adresse du groupe ou d'une de ses
    publications → ✅ « introuvable » (404). Groupe **visible** : le membre retiré voit « Nouvelle demande possible
    le … » (30 jours).
14. Modération d'un groupe : la publication « Vends corrigés… » a été signalée 2 fois par le seed ; un 3e signalement
    la masque. Créateur → Gérer → **Modération** → ✅ Retirer (explication obligatoire), Remettre en ligne ou
    **Transmettre** à l'administration (automatique après 72 h). Admin → Modération → onglet **Clubs & groupes** →
    ✅ toutes les publications signalées des clubs et groupes, les transmises en tête (pastille « Transmis »).
14 bis. Commentaires (moteur commun) : sous une publication du groupe, un étudiant apparaît « Prénom N. ». Signaler
    un commentaire → Gérer → **Modération** → bloc **Commentaires** → ✅ il y est (seulement les commentaires de CE
    groupe) avec **Rejeter les signalements**, **Retirer** (motif) et **Transmettre**. Avant transmission, l'admin le
    voit déjà (Modération → Clubs & groupes → **Commentaires signalés**), sans pastille ; après **Transmettre** →
    ✅ il passe en tête avec la pastille « Transmis ». L'admin peut retirer un contenu signalé même non transmis (cas
    grave), motif obligatoire ; il ne voit jamais le contenu NON signalé d'un groupe secret. Retirer avec un motif →
    ✅ l'auteur du commentaire voit « Retiré par la modération : motif », les autres
    ne le voient plus ; Gérer → Paramètres → historique : « Transmission » et « Retrait ». L'auteur d'une publication
    peut **Supprimer** un commentaire sous sa publication.
15. Compte suspendu : `etudiant.suspendu@example.com` → ✅ connexion refusée ; il n'apparaît pas dans les membres
    de Révisions Analyse 1. Admin → Comptes → réactiver → ✅ il réapparaît, avec son rôle.

**Fil**

16. `etudiant.verifie@example.com` → Accueil → filtre **Clubs & groupes** → ✅ les publications des clubs suivis et
    des groupes dont il est membre (avec le nom du club ou du groupe en en-tête) ; elles apparaissent aussi dans
    **Tout**, et comptent dans la pastille de l'onglet.

## 15. Organisation façon réseau social (toutes les pages membres)

Mobile d'abord (390 px de large) puis ordinateur (fenêtre large). Aucune nouvelle fonctionnalité : même contenu,
mieux rangé.

1. **En-tête** : logo, recherche (✅ grisée : pas encore disponible), avatar à initiales. Ordinateur : onglets
   Accueil, Emploi du temps, Ressources, Clubs (icône au-dessus du libellé, trait violet sous l'onglet actif) et
   **Moi ▾** ; mobile : les onglets sont en bas, **Profil** compris. Aucun bouton « Déconnexion » visible en permanence.
2. **Menu avatar** (clic sur les initiales ou **Moi ▾**) → ✅ nom et classe, **Voir mon profil**, **Mes dépôts**,
   **Ma classe** et **Mes annonces** (délégué), **Changer de mot de passe**, **Se déconnecter**. Il se ferme au clic
   à côté ou avec Échap.
3. **Accueil, ordinateur** : 3 colonnes. À gauche la carte profil (initiales, nom, classe, raccourcis), au centre
   les filtres puis le fil, à droite **Aujourd'hui** (date, semaine A / B, cours du moment), **Ma classe** (délégué)
   et **Clubs à découvrir**. Fenêtre moyenne : la colonne de gauche disparaît. **Mobile** : une colonne, Aujourd'hui
   en haut, filtres sur une ligne qui défile (jamais sur deux lignes), cartes d'un bord à l'autre de l'écran.
4. **Une seule forme de carte** dans le fil : annonce, publication de club ou de groupe, nouvelles ressources ont
   toutes ✅ avatar + nom en haut, puis « catégorie · cible · date » en gris, le contenu, les compteurs
   (« 3 intéressés · 1 commentaire ») et une barre d'actions de même largeur (**Lire**, **Commenter**, **Ça
   m'intéresse**, **Voir les ressources**). **Commenter** ouvre la page directement sur les commentaires.
5. **Menu ⋯** : sur une publication de club ou de groupe (page du club, page de la publication) → ✅ **Signaler**
   et, pour l'auteur ou l'équipe, **Supprimer** (en rouge). Plus de « Signaler » flottant sous les cartes.
6. **Page d'un club ou d'un groupe** : ✅ lien **← Clubs** en haut (plus les onglets Clubs / Groupes), bannière
   grise, logo qui la chevauche, nom, « catégorie · abonnés · membres », badge de ton rôle ; une action principale
   (**Suivre**, **Demander à rejoindre** ou **Accepter l'invitation**), **Je suis membre**, **Gérer** (équipe) et
   **⋯** (Quitter, Annuler ma demande). Onglets soulignés **Publications / Membres / À propos** ; sur ordinateur,
   « À propos » est en colonne à gauche (l'onglet disparaît).
7. **Clubs** : **Mes clubs** en rangée compacte de logos (qui défile sur mobile), puis l'annuaire ; le badge
   Membre / Abonné est toujours au même endroit (en bas à droite de la carte).
8. **Profil** : ✅ en-tête avec bannière, initiales, nom, « rôle · classe » et **Compte vérifié** ; puis des cartes
   en lignes de réglages : Compte (e-mail jamais coupé au milieu d'un mot), Classe (**Changer de classe ›**),
   Clubs, Confidentialité, Sécurité (**Changer de mot de passe ›**, **Déconnecter tous mes appareils ›**, **Se
   déconnecter** en rouge).
9. **Onglets de section** partout (gestion d'un club, modération, ressources…) : une seule forme, soulignée ;
   seules les **pastilles** servent de filtres.
10. Rien ne dépasse de l'écran sur téléphone (pas de défilement horizontal de la page).
11. **Apparence** : menu avatar (ou Profil → Apparence) → **Clair / Sombre / Système** → ✅ le site change tout de
    suite, le choix est gardé après rechargement (sans flash blanc) ; « Système » suit le téléphone. L'espace
    admin a le même choix dans son menu latéral.
12. **Chargement** : à l'ouverture du site, écran de chargement (logo et barre) ; ensuite, pendant les chargements,
    des **squelettes** gris à la forme du contenu (cartes du fil, clubs, emploi du temps), jamais « Chargement… ».
13. **Confirmations** : Quitter un club, Supprimer une publication… → ✅ boîte du site (en bas de l'écran sur
    téléphone) avec **Annuler** et le verbe de l'action (« Quitter », « Supprimer ») ; Échap ou clic à côté =
    Annuler. Plus aucune fenêtre grise du navigateur.
14. Mode **sombre** : gris neutres (pas de teinte bleue), cartes séparées par un fin contour.
15. **Pages de détail** (annonce, publication, ressource) : lien retour en haut, une **carte principale** (auteur,
    « catégorie · cible · date », titre, texte, pièces jointes dans la carte) avec le menu **⋯** (Modifier, Signaler,
    Supprimer, versions précédentes) ; sur ordinateur, une **colonne à droite** (À propos de l'annonce ; club ou
    groupe de la publication ; Télécharger et informations de la ressource).
16. **Commentaires** (+ réponses) : carte « Commentaires · 2 », saisie en haut (initiales, champ qui s'agrandit, flèche d'envoi,
    Ctrl + Entrée), commentaires en bulles avec la date, **Répondre** et un menu ⋯ (Signaler, Supprimer). Les
    réponses s'affichent en retrait sous le commentaire d'origine (un seul niveau : répondre à une réponse la range
    sous le même commentaire) ; Échap ou **Annuler** ferme la zone de réponse. Pas de « Répondre » sur un commentaire
    masqué. Après un signalement ou une suppression : notification brève en bas de l'écran.
    **Signaler** (annonce, publication, commentaire, ressource) ouvre une **fenêtre** : motifs en cartes à choisir,
    précision facultative, **Envoyer le signalement** ; Échap, la croix ou un clic à côté ferment.
    Les champs de saisie n'ont plus de halo coloré au clic (seule la bordure passe en violet).
17. **Ressource** : l'aperçu s'affiche directement (PDF ou image), sans bouton ; sur téléphone, **Ouvrir l'aperçu**
    pour un PDF, et **Télécharger** reste fixé en bas de l'écran.
18. **Formulaires** (Publier une annonce, Déposer une ressource, Créer un club / un groupe, Gérer → Paramètres) :
    sections **numérotées** en cartes (1 Contenu, 2 Catégorie, 3 Qui doit la voir…), options en **interrupteurs**,
    cibles du délégué et type de groupe en **cartes à cocher**. Sur ordinateur, **aperçu en direct** à droite : la
    carte telle qu'elle apparaîtra dans le fil (annonce) ou l'annuaire (club, groupe), mise à jour à chaque frappe.
    La **barre d'envoi** reste en bas de l'écran avec la raison quand le bouton est grisé (« Choisis au moins une
    cible », « Commence par envoyer le fichier »), puis « Tout est prêt. ».
19. **Ressources** : les matières qui ont du contenu en cartes (nombre de ressources), les autres repliées dans
    « Autres matières (10) · pas encore de ressource » ; page d'une matière vide → « Déposer la première ».
20. **Modération** (délégué, admin) : chaque contenu signalé et ses signalements (nombre, motifs, commentaires) dans
    **une seule carte** ; liste vide → « Rien à modérer ».
21. **Gérer un club / un groupe** : sur ordinateur, menu des sections à gauche (Demandes, Membres et rôles,
    Inviter, Modération, Paramètres) ; sur téléphone, onglets. Le stockage vidéo est dans **Paramètres**.
22. **Admin → Comptes** : une liste unique, une ligne par compte (initiales, nom, badges, e-mail, classe) ; une seule
    action visible selon le cas (**Valider**, **Réactiver**, **Renvoyer l'invitation**), le reste dans **⋯**
    (Nommer / Retirer délégué, **Suspendre** en rouge, avec confirmation) ; notification après chaque action.
23. **Connexion / inscription** sur ordinateur : panneau violet de présentation à gauche, formulaire à droite ; sur
    téléphone, logo au-dessus du formulaire.
24. Partout : squelettes pendant les chargements, états vides avec une icône et une explication.

## 16. Salles libres et jours sans cours (onglet **Salles**, ou **Emploi du temps → Salles** sur mobile)

Feature flag `ROOM_OCCUPANCY_ENABLED` : **désactivé par défaut en production**, activé en local dans `.env`. Désactivé :
pas d'onglet « Salles », pas de liens de salles, et toutes les routes des salles répondent 404. Statut toujours
« selon l'emploi du temps officiel », avec la date de la dernière synchronisation.

1. `etudiant.verifie@example.com` → Emploi du temps → ✅ sous-onglets **Ma semaine | Salles** ; dans les cartes de
   cours, la **salle est un lien** vers sa page.
2. **Salles → Maintenant** pendant les heures de cours → ✅ créneau en cours (ex. « 10:15 – 11:45 »), **Mes salles**
   (A-1 et 102, épinglées par le seed) en vert « Libre jusqu'à … » ou en corail « Occupée · matière · jusqu'à … »,
   puis les salles libres triées par durée (« toute la journée » en tête, puis « jusqu'à 15:30 »…), filtres
   bâtiment et type. Pendant une pause, le créneau suivant est utilisé.
   - Avant 08:30 → ✅ « Les cours n'ont pas encore commencé » (aucune liste) ; après le dernier créneau → « Les cours
     sont terminés » ; **dimanche** → « Pas de cours aujourd'hui » ; hors validité → « Hors période ». Jamais de
     liste de salles toutes « libres ».
   - L'heure est celle de la faculté (Africa/Tunis), même si le téléphone est réglé sur un autre fuseau.
3. **Chercher un créneau** → jour (limité à la validité de l'emploi du temps), créneaux (toucher un créneau, puis un
   autre pour prendre toute la plage), bâtiment, type, places minimum → ✅ seules les salles libres sur **tous** les
   créneaux choisis ; « jusqu'à … » après la plage.
4. Page d'une salle (ex. **A-1**) → ✅ bâtiment · type · étage · places, **Épingler / Épinglée**, puis la semaine
   (flèches ‹ ›, semaine A / B) : chaque cours avec matière, classes (« +6 » pour un cours commun, liste au survol),
   enseignant, pastille Cours / TD / TP ; « Libre toute la journée » les jours sans cours dans la salle.
5. **En fait occupée** (compte vérifié, pendant un créneau, salle libre selon l'emploi du temps) → ✅ notification ;
   la salle affiche « Signalée occupée (1) » pour les autres ; **Retirer mon signalement** possible. À **3
   signalements** de comptes différents, elle disparaît de la liste des salles libres. Le signalement expire à la fin
   du créneau. 10 signalements par jour au plus. `etudiant.nonverifie@example.com` : consulte et épingle, mais
   « Vérifie ton compte pour signaler » (le serveur refuse : 403).
6. `admin@fsmhub.local` → **Salles** → ✅ les 130 salles EduPage : bâtiment, type et étage **déduits du nom** en gris
   (placeholder), à corriger ; capacité à compléter ; **Masquée** pour ce qui n'est pas une salle (DEP CHIM, par le
   seed) ; « corrigée par … le … » ; **Valeurs déduites** pour revenir aux valeurs automatiques ; filtre « À
   compléter ». Une synchro EduPage ne touche jamais ces corrections (ni les favoris), même si EduPage change les
   identifiants des salles (nouvelle année).
7. Admin → **Jours sans cours** → ✅ « Vacances d'hiver » (21/12/2026 → 03/01/2027, par le seed). Ajouter « Semaine
   d'examens » sur une semaine en cours → côté étudiant : Emploi du temps → ✅ ces jours affichent le libellé, sans
   cours ; Salles → « Semaine d'examens » au lieu d'une liste. Supprimer la période → ✅ tout revient.

## 17. Réseau : profils, connexions, blocage, publications (onglet **Réseau**)

Navigation : barre sur **toute la largeur** (logo et recherche à gauche, onglets à droite) : **Accueil · Emploi du temps
(Ma semaine | Salles libres) · Réseau · Cours (si inscrit) · Ressources · Plus ▾ · Notifications · Moi ▾**. **Plus ▾** ouvre un
menu déroulant : Salles libres, Clubs, Groupes, Ma classe (délégué), Mes dépôts. Sur mobile **Accueil · Emploi (Ma semaine |
Salles libres) · Réseau · Ressources · Menu** (Mes cours, Clubs, Groupes, Ma classe, Paramètres). L'ancienne page Profil s'appelle **Paramètres** (`/parametres`) ; `/profil` ouvre ton profil public.
Seed : `etudiant.verifie` est connectée à `delegue`, `club.responsable` et `etudiant.td2`, a **reçu** une demande de
`club.redacteur` (avec un petit mot), en a **envoyé** une à `etudiant.mpsd`, et a **bloqué** `etudiant.invite`.
`club.admin` a choisi « Moi seul » pour sa liste de connexions. 4 publications (2 « Toute la FSM », 2 « Mes connexions »).

**Profil public**

1. `etudiant.verifie@example.com` → menu **Moi → Voir mon profil** → ✅ `/membres/…` : bannière (fond uni sans image),
   initiales, nom, « LEEA · 1re année » (jamais la classe exacte), bio, « 3 connexions », onglets **Publications · À
   propos · Ressources · Connexions** (sur ordinateur, « À propos » est dans la colonne de gauche : compétences, liens
   LinkedIn / GitHub, clubs confirmés). ✅ Aucun **groupe** n'apparaît, et les ressources déposées en **anonyme** non plus.
2. **Modifier le profil** → bio (300 caractères), compétences (Entrée pour ajouter, 15 au plus), liens →
   ✅ un lien `http://` ou un GitHub sur gitlab.com est refusé avec un message clair.
3. Icône appareil photo sur la photo → **Choisir une photo** → fenêtre de **recadrage** (glisser, zoomer, rond) →
   Enregistrer → ✅ la photo apparaît partout : menu Moi, carte de l'accueil, commentaires, listes de membres. Même chose
   pour la **bannière** (format large 3:1). Retirer → ✅ retour aux initiales.
   - L'adresse d'une photo (`/media/…`) ouverte dans une fenêtre de navigation privée → ✅ **401** (réservée aux
     comptes connectés). Changer de photo → ✅ nouvelle adresse (l'ancienne n'existe plus).
4. Profil d'un enseignant (`enseignant@example.com`, depuis un commentaire d'annonce) → ✅ badge **Enseignant**.
5. `etudiant.nonverifie@example.com` → `/membres/<adresse>` → ✅ « Vérifie ton compte pour voir les profils ».

**Connexions** (`etudiant.verifie`, onglet **Réseau**)

6. ✅ pastille « 1 » sur l'onglet Réseau ; **Invitations** : `club.redacteur` avec son petit mot → **Accepter** →
   ✅ « Vous êtes maintenant connectés », il passe dans **Mes connexions**.
7. **Envoyées** : la demande à Sarra (`etudiant.mpsd`) → **Retirer** → ✅ disparaît.
8. `etudiant.mpsd` envoie une demande à `etudiant.verifie` → `etudiant.verifie` **Ignorer** → ✅ disparaît de ses
   invitations, mais `etudiant.mpsd` voit toujours « Demande envoyée » (l'expéditeur n'est pas prévenu).
   **Refuser** à la place → ✅ sur le profil, `etudiant.mpsd` lit « Nouvelle demande possible à partir du … » (30 jours).
9. Demandes croisées : A envoie à B, puis B ouvre le profil de A et clique **Accepter** (ou « Se connecter ») →
   ✅ une seule connexion.
10. Profil d'une connexion → **Connecté ▾ → Supprimer la connexion** → ✅ ses publications « Mes connexions »
    disparaissent **aussitôt** du fil.
11. **Personnes que vous pourriez connaître** (accueil et page Réseau) → ✅ raison affichée (« Même classe », « 2 connexions
    en commun », « Club Robotique »…) ; jamais un compte bloqué ni un compte « Ne pas apparaître dans les recherches ».

**Confidentialité** (Paramètres → Confidentialité)

12. `etudiant.verifie` → profil de `club.admin` (« Moi seul ») → ✅ « 1 en commun » **sans** noms ni photos, onglet
    Connexions « Liste privée ».
13. Régler « Qui peut m'envoyer une demande : Les connexions de mes connexions » → sans recharger, depuis un autre
    compte sans connexion commune → ✅ « Cette personne n'accepte que les demandes des connexions de ses connexions ».
    « Qui voit mes connexions : Mes connexions » → ✅ le nombre de connexions disparaît pour les autres, aussitôt.

**Blocage**

14. `etudiant.verifie` → Paramètres → **Comptes bloqués** → ✅ Omar (`etudiant.invite`). `etudiant.invite` ouvre le profil
    de `etudiant.verifie` → ✅ « Profil introuvable » ; leurs publications et commentaires (fil, annonces, clubs) sont
    masqués **dans les deux sens** ; elle n'apparaît ni dans la recherche d'invitation d'un groupe ni dans les
    suggestions ; dans la liste des membres d'un club, son nom reste **sans lien ni photo**. Une annonce ou une
    publication au nom d'un club reste visible (seuls les commentaires sont masqués).
15. **Débloquer** → ✅ le profil revient (la connexion, elle, ne revient pas).

**Publications**

16. Accueil → **Quoi de neuf, Yasmine ?** → texte (Markdown), jusqu'à 10 images, lien YouTube / Facebook (lecteur au
    clic), **Mes connexions / Toute la FSM** (mémorisé) → Publier → ✅ en tête du fil, filtre **Réseau**.
17. **J'aime** → compteur ; clic sur le compteur → ✅ liste des personnes. **Commenter**, répondre à un commentaire
    (✅ le compteur « N commentaires » de la publication suit). Sur **sa** publication, menu ⋯ d'un commentaire d'un
    autre → ✅ **Supprimer** (pas **Rétablir** : la modération reste à l'admin). Signaler deux fois le même
    commentaire → ✅ « Tu as déjà signalé ce contenu ».
18. Menu ⋯ de sa publication : **Modifier** (✅ « modifiée »), **Désactiver les commentaires** (✅ « Commentaires
    fermés »), **Supprimer**. Sur la publication d'un autre : **Signaler**, **Bloquer**.
19. Limites : compte vérifié depuis moins de 24 h → ✅ 3 publications par jour au plus ; sinon 10 par heure, 30
    commentaires par heure (messages clairs).

**Modération** (`admin@fsmhub.local`)

20. 3 comptes différents signalent une publication → ✅ elle disparaît partout (fil, profil, lien direct) sauf pour son
    auteur (« Masquée après des signalements ») et l'admin. Admin → **Modération → Réseau** → ✅ la publication, les
    motifs ; **Remettre en ligne** ou **Retirer** (motif obligatoire) ; ✅ journal en bas (qui, quand, quoi, pourquoi).
20 bis. Même page, bloc **Commentaires** → ✅ le commentaire « Vends corrigés… » du seed (1 signalement, motif « Vente de
    corrigés »), **Ouvrir** mène à la publication. **Rejeter les signalements** → ✅ il disparaît de la file, le journal
    indique « Signalements classés · Commentaire ». Un commentaire signalé par 3 comptes → ✅ masqué pour les autres
    (« Commentaire masqué… »), visible par son auteur et l'admin, dans la file avec **Rétablir** ; **Retirer** (motif)
    → ✅ l'auteur reçoit « retiré par la modération ».
21. Signaler une **photo** depuis le menu ⋯ d'un profil → Modération → Réseau → **Retirer la photo** → ✅ initiales.
22. Admin → **Comptes** → ⋯ **Suspendre la publication** (24 h / 7 jours / 30 jours / date, motif) → ✅ badge
    « Publication suspendue jusqu'au … » ; le compte lit toujours tout, mais publier ou commenter → message avec la date
    et le motif ; son profil l'indique. **Lever la suspension** → ✅ il publie de nouveau.
23. Admin → Comptes → suspendre `etudiant.suspendu` (déjà fait par le seed) → ✅ son profil est introuvable ; réactiver
    → ✅ il est toujours connecté à `etudiant.verifie`.

## 18. Recherche globale (barre de l'en-tête, loupe sur mobile)

Chaque module cherche dans ses propres données avec ses propres règles : rien n'apparaît dans la recherche qu'on ne
pourrait pas ouvrir ailleurs. Le texte recherché n'est jamais écrit dans les journaux (ni l'API, ni nginx).

1. `etudiant.verifie@example.com` → clic dans **Rechercher** (champ vide) → ✅ « Recherches récentes » (vide au
   début : « Personnes, clubs, ressources… »).
2. Taper `rob` → ✅ après un court instant, suggestions groupées : **Clubs et groupes** (Club Robotique FSM),
   **Publications** (« robot suiveur de ligne »), éventuellement Ressources ; le terme est en gras ; « Voir tout ·
   … » par groupe et « Voir tous les résultats pour “rob” ». Clavier : ↓ ↑ puis Entrée ouvre l'élément, Échap ferme.
3. **Accents, casse, fautes de frappe** : `electronique`, `ÉLECTRONIQUE` → mêmes résultats ; personnes : `rania`,
   `bouazis` (faute), `yasmin verifie` → ✅ Rania Bouaziz, Yasmine Verifiee (photo, « LEEA · 1re année »,
   badge « Connexion » pour mes connexions, en tête).
4. Personnes à partir de **3 caractères** : `ra` → ✅ « Personnes : tape au moins 3 caractères » (les autres types
   s'affichent) ; `ran` → Rania apparaît.
5. Entrée → **page de résultats** `/recherche?q=…` : pastilles **Tout · Personnes · Clubs et groupes · Ressources ·
   Annonces · Publications · Salles** avec les nombres (« 99+ » au-delà), 5 résultats par section en « Tout »,
   20 par page avec « Afficher plus » sur un type. Aucun résultat → « Vérifie l'orthographe… ».
6. **Recherches récentes** : rouvrir le champ vide → ✅ les dernières recherches, « × » pour en effacer une,
   **Tout effacer** ; se déconnecter puis se reconnecter → ✅ liste vide (gardée sur l'appareil seulement).
7. Mobile : la **loupe** de l'en-tête ouvre une recherche plein écran (← pour revenir), mêmes suggestions.

**Ce qui ne doit jamais apparaître** (`etudiant.verifie`)

8. `projet tutoré` → ✅ le groupe secret « Projet tutoré L1 » apparaît (elle en est membre, badge « Groupe
   secret ») ; avec `etudiant.td2` → ✅ absent.
9. `omar` / `hamdi` → ✅ Omar Hamdi absent (bloqué) ; et `etudiant.invite` ne trouve pas Yasmine.
10. Paramètres → « Ne pas apparaître dans les recherches » coché par un compte → ✅ il disparaît des résultats des
    autres (et des suggestions de connexions) ; `walid` → ✅ compte suspendu absent ; `admin` → ✅ aucun compte
    d'administration.
11. Une publication « Mes connexions » d'Ahmed (`etudiant.td2`) est trouvée par Yasmine (connectés) mais pas par
    `etudiant.mpsd` ; une annonce ciblée sur une autre classe n'est jamais trouvée.
12. `etudiant.nonverifie@example.com` → `rob` → ✅ « Vérifie ton compte pour chercher des personnes… » ; seules les
    **salles** sont cherchées (`201`, `inf` si le flag des salles est actif).

**Anti-aspiration**

13. 60 recherches par minute et par compte : au-delà → « Trop de recherches en une minute : patiente un instant ».
14. Personnes : 100 résultats au plus par recherche (5 pages) → « précise le nom » ; au-delà de 300 recherches
    renvoyant des personnes en une heure, les personnes sont masquées (les autres types restent) avec un message.
    Admin → **Comptes** → ✅ encadré « Recherches de personnes plafonnées · 30 derniers jours » (compte, heures,
    dernière fois ; jamais les termes). Ce plafond est vérifié par les tests automatiques.

## 19. Notifications (cloche de l'en-tête, page **Notifications** sur mobile)

Les notifications sont créées en arrière-plan : comptez une à deux secondes après l'action. Aucune n'est envoyée par
e-mail. Le seed remet `etudiant.verifie` dans un état connu : réglages par défaut, rien de coupé, une notification
« … et 2 autres ont aimé ta publication » non lue.

**Cloche et centre de notifications**

1. `etudiant.verifie@example.com` → ✅ cloche **Notifications** dans l'en-tête avec une pastille rouge (nombre de non
   lues). Ordinateur : clic → panneau sous la cloche ; mobile : la cloche (en haut) ouvre la page `/notifications`.
2. ✅ « [dernière personne] et 2 autres ont aimé ta publication » : **une seule** notification pour les 3 J'aime (photo de
   la dernière personne), puis le commentaire du délégué et la demande de connexion de club.redacteur. Les non lues
   sont sur fond teinté avec un point violet.
3. Clic sur une notification → ✅ le contenu s'ouvre (publication, profil, club…) et la notification passe en lue ;
   la pastille diminue. **Non lues** : n'affiche que les non lues. **Tout marquer comme lu** → pastille à 0.
4. ⋯ d'une notification → **Retirer cette notification** → ✅ elle disparaît.
5. **Temps réel** : deux navigateurs. Dans le second, `club.redacteur` aime une publication de `etudiant.verifie`
   (Réseau) → ✅ dans le premier, la pastille augmente sans recharger la page (sinon, au plus 60 s plus tard).
6. **Jamais pour sa propre action** : `etudiant.verifie` aime sa propre publication → ✅ aucune notification.

**Chaque événement, au bon destinataire**

7. Réseau : demande de connexion (destinataire), acceptation (demandeur), J'aime regroupés, commentaire (auteur de la
   publication), réponse (auteur du commentaire).
8. Clubs : `club.responsable` publie dans le Club Robotique → ✅ abonnés et membres notifiés (pas l'auteur) ;
   « Je suis membre » puis confirmation / refus → ✅ le membre est notifié ; changement de rôle → ✅ « Tu es
   maintenant … » ; demande de création de club validée ou refusée par l'admin → ✅ avec le motif du refus.
9. Événement de club avec « Ça m'intéresse » → ✅ rappel « … commence dans 1 heure » une heure avant (événement
   supprimé : plus de rappel ; date modifiée : rappel décalé).
10. Groupes : invitation (`etudiant.invite`), demande pour rejoindre (✅ les administrateurs du groupe sont notifiés),
    demande acceptée, nouvelle publication (✅ membres seulement, pas les invités).
11. Annonces : une annonce ciblée sur LEEA1ATD1TP1 → ✅ notifie `etudiant.verifie`, pas `etudiant.mpsd` ; commentaire
    sur une annonce → ✅ son auteur est notifié.
12. Modération : 3 signalements d'une publication → ✅ l'auteur reçoit « … masqué après plusieurs signalements », et
    l'admin **une** notification « N nouveaux éléments à modérer (réseau) » (regroupée, remise à zéro une fois lue) ;
    retrait avec motif → ✅ l'auteur voit le motif ; suspension de publication → ✅ notifiée avec la raison.
13. Compte : `delegue` valide un camarade (Ma classe) → ✅ « Ton compte a été vérifié par … » ; l'admin le passe
    délégué → ✅ « Tu es maintenant délégué de ta classe ».

**Blocage et contenu devenu inaccessible**

14. `etudiant.verifie` bloque un compte qui l'a notifiée → ✅ ses notifications disparaissent, et ce compte ne la
    notifie plus (même via une publication de club).
15. Une publication supprimée, masquée ou un groupe quitté → ✅ la notification affiche « Contenu indisponible », en
    italique, sans aucun extrait ; clic → « Ce contenu n'est plus disponible ».

**Réglages** (Paramètres → **Notifications**, ou ⚙ dans le panneau)

16. Par catégorie : **Push et appli / Dans l'appli / Désactivé**. ✅ « Compte » et « Modération » n'ont pas
    « Désactivé » (toujours dans l'appli). Désactiver « Clubs et groupes » → plus aucune publication de club notifiée.
17. ⋯ d'un club, d'un groupe, d'une publication du réseau ou d'une publication de club → **Couper les notifications**
    → ✅ plus rien pour ce contenu ; la liste « Notifications coupées » des Paramètres permet de **Réactiver**.
18. Heures calmes : case à cocher et horaires (22:00 → 07:00 par défaut, heure de Tunis).

**Push sur téléphone** (nécessite des clés VAPID dans `.env` : `scripts/generate-vapid-keys.ps1`, puis relancer
l'API ; en local, Chrome accepte `http://localhost`, un téléphone exige HTTPS)

19. Bandeau « Ne rate pas l'essentiel » dans la liste → **Activer** → ✅ écran d'explication d'abord (ce qui sera
    envoyé, heures calmes, groupes secrets), **puis seulement** la demande d'autorisation du navigateur.
    « × » : le bandeau ne revient plus sur cet appareil (Paramètres → Activer reste possible).
20. iPhone dans Safari (pas installé) → ✅ « Sur iPhone : installe d'abord myFsm » avec les étapes Partager → Sur
    l'écran d'accueil.
21. Push activé, application fermée : demande de connexion reçue → ✅ notification du système ; clic → myFsm s'ouvre
    sur le profil et la notification est lue. Publication dans un **groupe secret** → ✅ texte neutre « Nouvelle
    publication dans un de tes groupes », jamais le nom du groupe ni le contenu.
22. Paramètres → « Appareils qui reçoivent le push » : ✅ « Cet appareil », date du dernier envoi, **Retirer** ;
    **Se déconnecter** → ✅ l'appareil ne reçoit plus les push du compte.
23. **Déconnexion de partout** (Paramètres → Sécurité) dans un autre navigateur → ✅ le temps réel du premier
    navigateur est coupé immédiatement (puis la session se ferme à la requête suivante). Idem quand l'admin
    suspend le compte ou retire la vérification.

## 20. Classroom : cours, supports, devoirs, rendus et notes (onglet **Cours**)

Feature flag `CLASSROOM_ENABLED` (`true` dans le `.env` local, **`false` par défaut en production**). Le seed crée le
cours « Électronique analogique » (classes LEEA1ATD1TP1 et TP2) avec `enseignant@example.com` (pilote, propriétaire)
et `enseignant2@example.com` (co-enseignant), deux chapitres de supports et trois devoirs.

**Accès et pilote**

1. `etudiant.verifie@example.com` → ✅ onglet **Cours** dans l'en-tête (mobile : **Menu → Mes cours**) et carte
   « À rendre bientôt » sur l'accueil. `etudiant.mpsd@example.com` (inscrit à aucun cours) → ✅ ni onglet ni carte.
2. `enseignant@example.com` → **Cours** → ✅ **Nouveau cours** (enseignant pilote). `enseignant2@example.com` (non
   pilote) → ✅ voit le cours dont il est co-enseignant, mais pas de bouton « Nouveau cours ».
3. Admin → **Classroom** → ✅ liste des enseignants pilotes (ajouter, retirer), **Créer un cours pour un
   enseignant**, encadré **Stockage** (aussi sur le tableau de bord) : par module (ressources, vidéos et miniatures des
   clubs, photos du réseau, avatars et bannières, pièces jointes des annonces, cours et archives ZIP), par cours, alerte à
   80 %. Les fichiers envoyés avant cette version sont rattrapés au démarrage (taille lue dans le stockage).
4. Mettre `CLASSROOM_ENABLED=false` puis `docker compose up -d api` → ✅ plus d'onglet Cours, les pages répondent
   « pas encore ouverts », l'admin voit « Le Classroom est désactivé ».

**Cours**

5. Nouveau cours : filière et niveau → ✅ matières de l'emploi du temps ; classes du niveau à cocher (+ une classe
   d'une autre filière pour un cours commun), titre, semestre, description. ✅ Les étudiants vérifiés des classes sont
   inscrits automatiquement (Participants → par classe).
6. Paramètres → **code d'accès** (copier, nouveau code). `etudiant.td2` (autre classe) → Cours → « J'ai un code
   d'accès » → ✅ « Demande envoyée » ; l'enseignant la voit dans Participants (notifié) → **Accepter** → ✅ le cours
   apparaît pour Ahmed. Retirer un étudiant → ✅ il perd l'accès (ses rendus restent pour l'enseignant) ;
   **Réintégrer** le remet.
7. Participants → ajouter un co-enseignant (comptes enseignants seulement) ; le retirer → ✅ le cours disparaît de
   ses cours et ses adresses répondent « introuvable ».
8. Changement de classe : un étudiant de TP1 passe en LEEA1ATD2TP3 (Paramètres → Classe) → ✅ le cours passe dans
   « Anciens cours » : seulement **Mes devoirs**, ses rendus et notes en lecture seule, aucun nouveau rendu.
9. Paramètres → **Archiver** (propriétaire seulement) → ✅ lecture seule partout, « aucun rendu possible » ;
   **Désarchiver** (propriétaire ou admin).

**Flux et supports**

10. Flux : annonce de l'enseignant (Markdown : gras, listes, liens) → ✅ les étudiants sont notifiés (dans l'appli) ;
    commentaires et réponses, signalement (masqué au 3e, l'enseignant peut **Rétablir**).
11. Supports : chapitres (ajouter, renommer, monter / descendre, supprimer), supports **Fichier** (PDF, photos, DOCX,
    PPTX, 20 Mo), **Lien**, **Texte** → ✅ aperçu et téléchargement (URL de 5 minutes).

**Devoirs (étudiant : `etudiant.verifie`)**

12. **À rendre** : triés par date limite (heure de Tunis). « TP 1 » : énoncé, pièce jointe, date limite, statut
    « Rendu » (2 versions déposées par le seed).
13. Ajouter des fichiers (PDF, photos assemblées en un PDF, DOCX, PPTX, **ZIP**, 25 Mo chacun ; 10 fichiers et 50 Mo
    par rendu) → **Rendre une nouvelle version** → ✅ nouvelle version en haut de l'**accusé de réception** : date et
    heure à la seconde (serveur), qui a déposé, nom, taille et **SHA-256** de chaque fichier. Un `.exe` renommé en
    `.zip` est refusé.
14. « TP 0 » (date passée, retards acceptés) : le délégué a rendu en retard → ✅ « Rendu en retard » et sa **note
    publiée** (13,5 / 20 + commentaire). Un devoir « retards refusés » après la date → ✅ « La date limite est
    passée », aucun rendu possible.
15. « Projet — Oscillateur » (binôme formé par les étudiants) : ✅ « Mon groupe : Les oscillateurs » (Yasmine +
    délégué), un seul rendu pour les deux ; créer / inviter / accepter / quitter avant le verrouillage.
16. Confidentialité : un étudiant ne voit **que** sa note ; jamais de classement ; la moyenne seulement si
    l'enseignant l'affiche (et à partir de 5 notes publiées). Ouvrir l'adresse d'un rendu d'un autre → ✅ introuvable.

**Correction (enseignant)**

17. Devoir → **Rendus** : tableau (statut, date, version, note ; « a quitté le cours » le cas échéant). Clic sur une
    ligne → versions avec aperçu / téléchargement, note + commentaire → **Enregistrer en brouillon** (invisible pour
    l'étudiant) ou **Enregistrer et publier**. **Publier les notes** publie tous les brouillons (chaque étudiant est
    notifié). Groupe : « Même note pour tout le groupe », puis ajustable par personne. Un rendu noté est fermé pour
    l'étudiant : **Rouvrir le rendu** (fenêtre de correction) → ✅ la note repasse en brouillon, l'étudiant est prévenu et
    peut déposer une nouvelle version.
18. **Tous les rendus (ZIP)** → préparé en arrière-plan → ✅ « Archive prête » (un dossier par étudiant / groupe).
    Paramètres du cours → **Exporter les notes (CSV)** → ✅ s'ouvre dans Excel avec les accents ; un titre de devoir
    commençant par `=` est affiché tel quel (jamais exécuté comme formule).
19. **Prolongations** : pour un étudiant ou un groupe → ✅ statut recalculé, étudiant notifié. Modifier la date limite
    d'un devoir déjà rendu → ✅ statuts recalculés (rendu / en retard).
20. **Groupes** (devoir en groupe) : former un groupe parmi les « sans groupe » ; à la date de verrouillage, les
    enseignants reçoivent la liste des étudiants sans groupe.

**Notifications** (Paramètres → Notifications : « Devoirs et notes » en push par défaut, « Supports et annonces des
cours » dans l'appli) : nouveau devoir, nouveau support, note publiée, commentaire de l'enseignant, prolongation,
rappel 24 h avant la date limite **seulement si rien n'est rendu** (pendant les heures calmes, il part à 07:00).

## 21. Bouton « Publier » et ressources jointes

1. `etudiant.verifie@example.com` → en-tête : bouton **Publier** (sur mobile, le « + ») → ✅ une fenêtre propose
   seulement ce qui m'est permis : **Publication sur le réseau**, mes groupes (**Projet tutoré L1**, **Révisions
   Analyse 1**), **Ressource**. Pas d'« Annonce » pour un étudiant, ni de club dont je ne suis pas dans l'équipe
   (`club.responsable@example.com` voit, lui, le **Club Robotique**).
2. `delegue@example.com` → **Publier** → ✅ « Annonce » apparaît en plus (pour sa classe, son TD…).
   `enseignant@example.com` → ✅ « Annonce » (filière, niveau, toute la fac).
3. **Publication sur le réseau** → la fenêtre de rédaction s'ouvre → **Joindre une ressource** → onglet « Ma filière »
   (recherche) ou « Mes dépôts » → **Joindre** → ✅ elle apparaît dans le formulaire (3 au plus, ✕ pour la retirer) →
   Publier → ✅ dans le fil, un encadré mène à la page de la ressource. Une publication avec seulement une ressource
   (sans texte) est acceptée. Le seed en a déjà créé une : « Mon résumé est en ligne… ».
4. Même chose dans une **annonce** (étape « Pièces jointes ») et dans une **publication de club ou de groupe**.
5. Admin → retirer la ressource jointe (Modération → Ressources) → ✅ le lien disparaît de la publication et de
   l'annonce, le reste ne bouge pas (le fichier n'a jamais été copié).

## 22. Sécurité de la modération (revue de l'étape 5)

1. Un étudiant bloque un modérateur (ex. `etudiant.td2` bloque l'admin d'un groupe dont il est membre) puis
   commente → ce modérateur ouvre la publication → ✅ il voit encore ce commentaire et peut le **Retirer**.
2. Un modérateur (enseignant, admin de groupe, admin, délégué) ouvre le menu ⋯ du commentaire d'un autre → ✅ il n'a
   pas « Supprimer » mais **Retirer (motif)** : motif + précision → l'auteur voit « Retiré par la modération : … »,
   l'action est tracée. Sans motif → ✅ refusé.
3. Au 31e signalement en une heure dans un même module → ✅ « 30 signalements par heure au plus ».
4. L'auteur supprime son commentaire déjà signalé → ✅ la suppression est tracée (journal du réseau :
   « SuppressionParAuteur »).

## 23. Migration initiale (une seule migration par module)

Avant l’ouverture, les 38 migrations de développement sont remplacées par une migration initiale par module (11).
Le schéma produit est identique à l’ancien (colonnes, index, contraintes, fonctions, extensions comparés).

1. Après `docker compose up -d --build`, l’API démarre sans erreur (`docker compose logs api` : aucune exception de migration).
2. Connecte-toi, ouvre l’accueil, le Réseau, un club, les Ressources et la recherche (un nom avec accent, ex. « Hélène ») : tout s’affiche comme avant.
3. Publie un message sur le Réseau avec une ressource jointe : il apparaît.
## 24. Page d’accueil publique et logo (refonte)

1. Déconnecté, ouvre http://localhost:3000/accueil sur téléphone et sur ordinateur, en thème clair puis sombre.
2. Le logo est le « m. » blanc et jaune sur fond violet (onglet du navigateur, en-tête, pied de page, écran de chargement).
3. L’en-tête est aligné sur le contenu, avec une marge à gauche et à droite (pas collé aux bords).
4. À droite (ou en dessous sur téléphone) : une vraie capture de l’application posée sur la forme violette (rond jaune, carré vert), sans étiquettes autour.
5. Plus de « Projet étudiant, non officiel », de chiffres (classes, filières), de bloc « Bientôt » ni de « Ta place est prête » ; le pied de page n’a plus de phrase, seulement le logo.
6. Quatre fonctionnalités sous une ligne fine ; l’adresse @fsm.u-monastir.tn n’est jamais coupée.
7. Installe l’appli (PWA) sur téléphone : la nouvelle icône apparaît sur l’écran d’accueil.

## 25. Connexion et inscription (refonte)

1. Déconnecté, ouvre /connexion et /inscription sur ordinateur et sur téléphone, en clair puis en sombre : logo et formulaire centrés, pas de panneau sur le côté, textes au vouvoiement.
2. La carte du formulaire est carrée, sans ombre (un simple filet). Plus de « Projet étudiant, non officiel » nulle part.
3. Les libellés sont dans les champs : au centre quand le champ est vide, ils remontent en haut du champ dès que tu cliques ou tapes.
4. Aucune page ne défile, même sur un petit téléphone (ex. iPhone SE).
5. Connexion : « Se connecter » sans rien remplir → « Indiquez votre e-mail » et « Indiquez votre mot de passe » (le bouton n’est jamais grisé). L’œil affiche puis masque le mot de passe.
6. Inscription en 2 étapes (barre de progression) : prénom, nom, e-mail et mot de passe → classe. « Continuer » sur une étape incomplète montre ce qui manque ; « Retour » garde ce qui est déjà tapé.
7. Une adresse @fsm.u-monastir.tn comme e-mail personnel est signalée tout de suite.
8. Crée un vrai compte jusqu’au bout → compte créé, code dans Mailpit. Un e-mail déjà utilisé affiche l’erreur à la dernière étape.
9. Mot de passe oublié et activation par invitation : même mise en page, libellés dans les champs.

## 26. Accueil connecté et éditeur de publication (refonte)

1. Connecte-toi (ordinateur) : l’en-tête occupe toute la largeur avec une petite marge de chaque côté (éléments espacés) ; l’accueil occupe la largeur de l’écran sans grandes marges.
2. Toutes les cartes (fil, profil, colonne de droite, Ressources, Emploi du temps…) sont carrées, sans ombre, avec un filet fin. Les fenêtres (publier, confirmer) et les menus restent arrondis.
3. Les publications du fil sont rapprochées (petit espace entre elles), épinglées comprises.
4. Fais défiler un long fil : les colonnes latérales restent visibles ; si elle est plus haute que l’écran, elle défile seule (molette au-dessus d’elle). « À rendre bientôt » n’apparaît que s’il y a quelque chose à rendre.
5. Téléphone : au-dessus du fil, seulement « Aujourd’hui » (et le bloc délégué) ; plus de salles libres ni de suggestions avant le fil.
6. « Quoi de neuf ? » : barre Gras · Liste · Liste numérotée · Lien. Tape un mot, clique Gras : il s’affiche en gras, sans « ** ». Fais une liste, ajoute un lien (Ctrl+K aussi). Publie : le rendu dans le fil est identique.
7. Modifie une ancienne publication qui contient du gras : le gras s’affiche directement dans l’éditeur.
8. Colle un texte copié d’un site : il arrive en texte simple (pas de couleurs ni de polices).
9. Même éditeur pour les publications de clubs et groupes et pour les annonces (plus d’onglet « Aperçu »).

## 27. Navigation, pages séparées, publication et profil (refonte, suite)

1. Plus aucun bouton « Retour » en haut des pages (annonce, ressource, cours, devoir, club, formulaires) : on utilise le retour du navigateur.
2. Onglet actif de l’en-tête (ordinateur et téléphone) : icône pleine et couleur violette, sans trait dessous ni fond.
3. Emploi du temps et Salles libres sont deux pages séparées (plus de bascule « Ma semaine | Salles libres ») : Salles libres est dans « Plus » (ordinateur) et dans « Menu » (téléphone).
4. Clubs et Groupes sont deux pages séparées (plus de bascule « Clubs | Groupes »).
5. Sous une publication aimée, la pastille bleue « J’aime » a le pouce bien au centre.
6. Ouvre une publication (Commenter, ou lien d’une notification) : la publication et ses commentaires à gauche, « Autres publications » puis « Personnes que vous pourriez connaître » à droite (en dessous sur téléphone). Idem pour une publication de club ou de groupe (la carte du club en premier).
7. Profil d’un membre : la bannière commence juste sous l’en-tête et est moins haute ; les publications ont exactement la même largeur que sur l’accueil (à droite : personnes à connaître).
8. « Publier » → un club ou un groupe : le formulaire s’ouvre directement dans la fenêtre ; publie : la page du club s’ouvre avec la publication.

## 28. Application mobile Android — lot 1 (sur ton téléphone)

**Préparation (une seule fois)**

1. Licences Android (à accepter toi-même) : dans un terminal, `flutter doctor --android-licenses`, puis réponds `y` à chaque licence.
2. Sur le téléphone : Paramètres → À propos du téléphone → touche 7 fois « Numéro de build » (les options pour les développeurs s’activent).
3. Paramètres → Système → Options pour les développeurs → active « Débogage USB ».
4. Branche le téléphone en USB, accepte « Autoriser le débogage USB » sur le téléphone. `flutter devices` doit le lister.
5. Téléphone et PC sur le même Wi-Fi. Adresse du PC : `ipconfig` → « Adresse IPv4 » (ex. 192.168.1.20).
6. Si le téléphone n’atteint pas le site : ouvre `http://192.168.1.20:3000` dans le navigateur du téléphone ; si la page ne s’ouvre pas, autorise le port 3000 dans le pare-feu Windows (Pare-feu Windows Defender → Paramètres avancés → Règles de trafic entrant → Nouvelle règle → Port TCP 3000 → réseau Privé).
7. Dans `mobile/` : `flutter run --dart-define=API_BASE_URL=http://192.168.1.20:3000` (l’appli s’installe et s’ouvre). L’adresse se change aussi dans l’appli, sans recompiler : lien « Serveur : … » sous les boutons du premier écran, sous la connexion, ou dans Moi → saisis `192.168.1.20:3000`, « Tester » puis « Enregistrer » (version de développement seulement).

**À vérifier**

1. Icône « m. » violette sur l’écran d’accueil du téléphone, nom « myFsm ».
2. Premier écran : « Le réseau des étudiants de la FSM. », boutons « Créer un compte » et « Se connecter ». Clair et sombre selon le téléphone.
3. Connexion : « Se connecter » à vide → messages sous les champs ; l’œil affiche le mot de passe ; mauvais mot de passe → message du serveur ; compte de test (`etudiant.verifie@example.com` / `Test-1234`) → accueil.
4. Ferme l’appli complètement puis rouvre-la : tu es toujours connecté (session gardée chiffrée sur le téléphone).
5. Inscription en 2 étapes (comme le site) ; adresse @fsm.u-monastir.tn refusée tout de suite ; choix de la classe en cascade ; un vrai compte se crée, le code arrive dans Mailpit.
6. Compte non vérifié : bandeau « Accès limité » sur l’accueil → « Vérifier » → adresse universitaire, code de Mailpit → « Compte vérifié ».
7. Mot de passe oublié : code dans Mailpit, nouveau mot de passe, retour à la connexion avec un message.
8. Accueil : « Aujourd’hui » (cours en cours avec la barre de progression, ou prochain cours), semaine A/B, puis le fil (filtres Tout, Réseau, Annonces, Ressources, Clubs & groupes), chargement en continu en descendant, tirer vers le bas pour actualiser.
9. Toucher une publication, une annonce ou des ressources : page « Bientôt dans l’appli » avec « Ouvrir sur le site » (lots suivants).
10. Emploi : jour par jour (bande des jours, glisser à gauche / droite), créneaux sans cours, ligne de l’heure actuelle, semaines précédente / suivante, icône « aujourd’hui ».
11. Hors connexion : consulte l’emploi du temps, passe le téléphone en mode avion, rouvre l’onglet Emploi → la semaine s’affiche avec « Hors connexion · Mis à jour le … ».
12. Notifications (cloche en haut) : nombre non lues, liste, toucher → bon écran, glisser vers la gauche pour retirer, « Tout marquer comme lu ».
13. Menu → Salles libres (si activées sur le serveur) : « Maintenant », filtres bâtiment / type, détail d’une salle avec sa journée (lecture seule). Désactivées : l’entrée n’apparaît pas.
13 bis. Adresse du serveur : « Serveur : … » → une mauvaise adresse affiche « Serveur injoignable… » et n’est pas enregistrée ; la bonne adresse « Le serveur répond », puis l’appli repart sur ce serveur (reconnexion demandée). L’adresse reste après redémarrage.
14. Moi (avatar en haut à droite) : nom, classe, « Compte vérifié », apparence Automatique / Clair / Sombre (gardée après redémarrage), « Se déconnecter » → premier écran.

## 29. Page d’accueil : section « L’application myFsm »

1. Ouvre /accueil (déconnecté) : sous les fonctionnalités, un bandeau violet clair « L’application myFsm » avec une vraie capture de l’emploi du temps de l’appli (coupée en bas du bandeau).
2. Sans liens de stores (par défaut) : sur un téléphone Android (Chrome), bouton « Installer l’application » → fenêtre d’installation du navigateur → l’icône « m. » arrive sur l’écran d’accueil ; sur iPhone (Safari), le mode d’emploi « Partager → Sur l’écran d’accueil » ; sur ordinateur sans proposition, une phrase qui invite à ouvrir myFsm sur le téléphone ; appli déjà installée : « myFsm est installée sur cet appareil ».
3. Avec les liens : dans `.env`, `ANDROID_APP_URL=https://play.google.com/store/apps/details?id=tn.myfsm.app` et/ou `IOS_APP_URL=https://apps.apple.com/…`, puis `docker compose up -d api` → boutons « Disponible sur Google Play » / « Télécharger dans l’App Store » (seulement ceux renseignés), ouverts dans un nouvel onglet. Une adresse en http est ignorée (pas de bouton).
4. Remets les deux variables vides tant que l’appli n’est pas publiée.

## 30. Application mobile — réseau, publications, ressources, annonces, clubs, cours, recherche, paramètres

0. Images : dans `.env`, `STORAGE_PUBLIC_URL=http://<IP du PC>:9000` puis `docker compose up -d api` (les adresses des images sont signées avec leur hôte). Les photos du fil, des clubs et des profils s’affichent sur le téléphone.
   Photos de profil, bannières et images des publications (servies par `/media`) : ✅ affichées (l’appli ouvre la session média comme le site). Le téléphone doit être sur le même réseau que le PC.
   Vidéo YouTube d’une publication : ✅ miniature avec bouton lecture ; un appui ouvre la vidéo dans YouTube.
   Changer l’adresse du serveur depuis Moi (connecté) : ✅ la fenêtre se ferme, retour à l’accueil déconnecté, pas de plantage.
   **Publier avec des fichiers, déposer une ressource (appli)**
   - « + » → Publication sur le réseau → Photos (galerie, plusieurs) puis Appareil photo : ✅ vignettes, croix pour retirer ; « Publier » attend la fin des envois.
   - Même fenêtre → Vidéo (lien YouTube) → ✅ miniature dans la publication ; Ressource → choisir un de mes dépôts → ✅ la publication affiche la ressource (titre, matière), un appui l’ouvre.
   - « + » → un club / groupe dont je suis membre → photos et ressource jointes : ✅ comme sur le site.
   - « + » → Déposer une ressource (ou Ressources → Déposer, ou une matière → Déposer) :
     1. Choisir un fichier (PDF, Word, PowerPoint) : ✅ envoi avec progression, « PDF · 1 p. », titre proposé ; ou Prendre des photos / Galerie → réordonner (flèches) → « Assembler et envoyer » : ✅ un seul PDF.
     2. Matière, type (Examen / Corrigé : année et session), titre, description, anonyme, règles cochées → Publier : ✅ page de la ressource. Sans matière, titre ou règles : message clair.
     Fichier déjà publié : ✅ la ressource existante est proposée. Plus de 20 Mo : ✅ refusé avant l’envoi.
   - Annonce : le choix n’apparaît que pour les comptes autorisés (enseignant, délégué, administration) et ouvre le site.
   - Réseau : ✅ Invitations, puis **Mes connexions**, puis (une fois les connexions affichées) Personnes que vous pourriez connaître.
   - Robustesse : quitter un écran pendant un envoi, un J’aime ou un commentaire (retour arrière immédiat) : ✅ pas de plantage. Jeton expiré pendant un envoi : ✅ le fichier repart (test automatique).
1. Fil : sous chaque publication du réseau, « J’aime » (le nombre change tout de suite) et « Commenter » (ouvre la publication).
2. Publication : texte en entier, commentaires (écrire, répondre, supprimer les siens ; commentaire retiré par la modération : mention grise).
3. Bouton « + » en haut : « Publication sur le réseau » (texte, visibilité Mes connexions / Toute la FSM) → la publication s’ouvre ; club ou groupe dont tu fais partie (équipe / membre) → publication du club ; « Annonce ou ressource » → le site.
4. Réseau (onglet) : invitations reçues (Accepter / Ignorer), personnes à connaître (Se connecter → « Demande envoyée »), mes connexions ; toucher une personne → son profil.
5. Profil : bannière, photo, nom, classe, présentation, compétences, bouton selon la relation (Se connecter, Demande envoyée, Accepter l’invitation, Connecté) ; Menu → Mon profil.
6. Ressources (onglet) : matières de ta filière (celles de ton emploi du temps en premier) → ressources d’une matière, filtre par type → fiche → « Ouvrir » / « Télécharger » (le fichier s’ouvre dans l’appli du téléphone).
7. Annonce (depuis le fil) : auteur et rôle, catégorie, classes visées, texte mis en forme, pièces jointes qui s’ouvrent, commentaires.
8. Menu → Clubs (recherche, Suivre / Abonné) ; Menu → Groupes (mes groupes) ; page d’un club ou groupe avec ses publications ; publication de club avec commentaires.
9. Menu → Cours (si l’espace de cours est activé) : mes cours → onglets Fil (messages + commentaires), Contenus (fichiers et liens qui s’ouvrent), Devoirs → devoir : consigne, pièces jointes, mon rendu et ma note ; dépôt : « Déposer sur le site ».
10. Recherche (loupe en haut) : personnes, clubs, ressources, annonces, publications, salles ; toucher un résultat ouvre le bon écran.
11. Menu → Paramètres : activer / couper chaque type de notification, heures calmes ; « Changer mon mot de passe ».

## 31. Application mobile — tous les écrans du site (sauf l'administration)

Téléphone branché en USB : `adb reverse tcp:3000 tcp:3000` et `adb reverse tcp:9000 tcp:9000`, serveur de l'appli `http://localhost:3000`
(`STORAGE_PUBLIC_URL=http://localhost:9000` dans `.env`). Plus aucune page « Bientôt dans l'appli ».

1. **Compte** : Moi → Modifier mon profil : bannière et photo (choisir, recadrer en glissant et zoomant, ✅ affichées), bio, compétences, liens → Enregistrer.
   Paramètres : compte, classe (Changer de classe → nouvelle classe, ✅ un changement par mois), notifications, clubs, confidentialité
   (recherches, demandes de connexion, liste de mes connexions), comptes bloqués (Débloquer), sécurité (mot de passe, déconnecter tous mes appareils).
   Compte avec mot de passe à changer ou classe à choisir (début d'année) : ✅ l'appli y conduit avant tout le reste.
2. **Délégué** : Menu → Ma classe → À valider → Valider ✅ ; Menu → Modération : ressources signalées, commentaires des annonces (Retirer, Rétablir, Rejeter).
3. **Ressources** : Mes dépôts ; une ressource à moi → ⋯ Modifier (informations), Supprimer ; celle d'un autre → ⋯ Signaler (motif) ✅ « Vous avez signalé… ».
   Modérateur : panneau Modération (motif, explication, Retirer / Remettre en ligne, historique).
4. **Publications** : ⋯ d'une publication à moi → Modifier (texte, photos, vidéo, ressources), Désactiver les commentaires, Supprimer ;
   d'un autre → Signaler, Bloquer. Profil d'un membre → ⋯ Supprimer la connexion, Annuler ma demande, Signaler le profil / la photo / la bannière, Bloquer.
   Commentaire → ⋯ Supprimer (le mien), Signaler ; modérateur : Retirer (motif), Rétablir, Rejeter les signalements. Publication de club → ⋯ Signaler / Supprimer.
5. **Annonces** (enseignant, délégué, admin) : « + » → Annonce : titre, texte, catégorie, cibles (délégué : ses cibles ; enseignant : portée, filière, niveau,
   section, TD, classe), pièces jointes, ressources, Important (épinglée jusqu'au…), retrait du fil, commentaires, aperçu → Publier ✅.
   Menu → Mes annonces, Expirées. Une annonce : ⋯ Modifier, Réactiver/Désactiver les commentaires, Versions précédentes, Supprimer ; lecteur : Signaler.
6. **Clubs et groupes** : Groupes → Invitations (Accepter, Refuser, Ignorer ce groupe), Mes groupes, Trouver un groupe ; « Créer un groupe » (visible / secret).
   Clubs → « Demander un club » (catégorie, contact ; ✅ en attente de validation). Un club : Suivre, Je suis membre (poste), onglets Publications,
   Membres, À propos ; ⋯ Annuler ma demande, Quitter. Un groupe : Demander à rejoindre, Accepter l'invitation.
   Équipe : Gérer → Demandes (Confirmer, Refuser), Membres et rôles (rôle, Passation, Retirer), Inviter (groupe : recherche par nom),
   Modération, Paramètres (modifier, historique, supprimer).
7. **Cours** (classe pilote) : étudiant : « J'ai un code d'accès », À rendre ; un devoir : ajouter des fichiers ou des photos (un PDF) → Rendre ✅
   accusé de réception (version, heure à la seconde, SHA-256) ; devoir en groupe : créer, inviter, accepter, quitter ; note et commentaire une fois publiés.
   Enseignant : Nouveau cours (filière, niveau, matière, classes) ; Flux (annonce, modifier, supprimer, commentaires) ; Supports (chapitres :
   ajouter, renommer, monter, descendre, supprimer ; support fichier, lien, texte) ; Devoirs → Nouveau devoir (énoncé, pièces jointes, date limite,
   barème, retards, groupe, moyenne) ; un devoir : Rendus (noter en brouillon, publier, rouvrir, archive ZIP), Groupes, Prolongations ;
   Participants (co-enseignant, demandes par code, retirer, réintégrer) ; Paramètres (code d'accès, modifier, archiver).
8. **Administration** : Menu → Administration (site) : ✅ « Administration sur le site » avec « Ouvrir sur le site ».

## 32. Trafic : robots, IA, aspiration, journal des visites

Préparation : `powershell -File scripts/update-geoip.ps1` (base DB-IP Lite dans `data/geoip`), puis `docker compose up -d --build`.

1. Navigateur : http://localhost:3000 s'ouvre normalement ; connexion, fil, images ✅.
2. Robots d'IA refusés (site et API) :
   `curl.exe -A "Mozilla/5.0 (compatible; GPTBot/1.2)" -i http://localhost:3000/` → ✅ 403 ;
   `curl.exe -A "Mozilla/5.0 (compatible; ClaudeBot/1.0)" -i http://localhost:3000/api/app/config` → ✅ 403.
3. Aspirateurs refusés : `curl.exe -i http://localhost:3000/` (User-Agent curl) → ✅ 403 ; `curl.exe -A "" -i http://localhost:3000/` → ✅ 403.
4. Faux Google : `curl.exe -A "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)" -i http://localhost:3000/` → ✅ 403 (l'adresse n'est pas à Google).
5. `http://localhost:3000/robots.txt` : ✅ lisible par tous ; Googlebot autorisé sur /, /accueil, /connexion, /inscription ; IA et autres robots refusés.
6. Débit : un script qui envoie plus de 300 requêtes par minute sans compte (même navigateur) → ✅ 429, puis 403 (IP bannie 1 h)
   après plusieurs dépassements. Connecté : limite par compte (600/min), plusieurs étudiants derrière la même IP ne se gênent pas.
   Pendant ce bannissement automatique, un étudiant **connecté** sur la même IP → ✅ le site et l'API fonctionnent normalement.
7. Un robot refusé à répétition (ex. 50 × `curl.exe http://localhost:3000/api/app/config`) → ✅ 403 à chaque fois, mais un
   navigateur sur la même machine reste autorisé (pas de bannissement de l'adresse).
8. Administration → Trafic : ✅ requêtes, adresses IP, robots bloqués, pays (base DB-IP ; « Réseau local » pour le PC),
   robots (GPTBot, curl…), requêtes par heure ; journal filtrable (IP, pays, décision, bloquées) sans chaîne de requête
   (aucun jeton ni texte de recherche) ; IP bannies : Bannir (motif, durée), Lever.
9. Conservation : 90 jours (`TRAFFIC_RETENTION_DAYS`), effacement automatique toutes les 6 h.

## Couvert uniquement par les tests automatiques

`dotnet test` (Docker requis) : clubs et groupes (nom unique sans accents ni casse, passation obligatoire avant de
partir, compte suspendu masqué avec rôles conservés, suppression logique puis nettoyage des fichiers, 404 après retrait
d'un groupe secret, invitations et demandes idempotentes, 50 invitations par jour, droits relus en base à chaque
action, vidéo en échec qui ne bloque pas la suivante, quota vidéo sur la taille finale, 10 groupes par compte,
recherche de comptes limitée, liens vidéo officiels seulement, escalade et réattribution du responsable), annonces (droits de publication par rôle, délégué limité aux cibles qui contiennent sa
classe, ciblage section / TD / classe, ordre des épinglées et une seule épinglée par délégué, expiration, historique
des modifications, 30 commentaires par heure, masquage des commentaires à 3 signalements, file admin des annonces
signalées, fil paginé et compteur de nouveautés), `npm test` dans `web/` (mise en forme des annonces : liens
dangereux et HTML ignorés), ressources (vrai type des fichiers, photos assemblées en PDF sans EXIF avec
empreinte stable, doublons, quota de 20 dépôts, limite de 100 aperçus / téléchargements par heure avec journalisation,
masquage à 3 signalements, droits des délégués), garde-fou de l'emploi du temps et application forcée, calcul des semaines A/B,
cours communs à plusieurs classes, délai de 30 jours entre deux changements de classe, réutilisation d'un refresh
token volé, expiration de session (30 j glissants, 90 j max), synchro nocturne, nouvelle année automatique,
rattachement des étudiants quand une classe change d'identifiant EduPage, modèle de chaque module identique à ses migrations, réseau (50 demandes par jour et 300 en attente, demandes croisées simultanées, noms des schémas OpenAPI uniques), recherche (contenus interdits jamais trouvés en suggestions comme en page complète, plafond de 300 recherches de personnes par heure et signalement à l'administration, 60 recherches par minute, termes absents des journaux, index utilisés et temps de réponse avec 5 000 comptes et 5 000 publications), notifications (chaque événement au bon destinataire, regroupement, blocage, contenu devenu inaccessible, push neutre des groupes secrets, annonce importante envoyée à la fin des heures calmes si toujours visible, plafond de 10 push par heure, abonnement expiré supprimé, service push en panne sans effet sur l'action, conservation 90 jours, fan-out d'une annonce à toute la fac avec 5 000 comptes, job interrompu au milieu d'un lot sans doublon, temps réel fermé au « logout partout », à la suspension et au retrait de la vérification), Classroom (pilote, inscription calculée et changement de classe, code d'accès, retrait, co-enseignant retiré sans accès, rendu à 23:59:59 accepté et à 00:00:00 refusé ou en retard, statuts recalculés quand la date limite change, rendu de groupe conservé quand un membre part, aucune lecture du rendu ou de la note d'un autre même par l'adresse, cours archivé sans rendu, empreinte SHA-256 du fichier stocké, ZIP jamais ouvert, 10 fichiers / 50 Mo par rendu, fichiers des versions intermédiaires supprimés 30 jours après la date limite avec l'accusé de réception intact, CSV avec BOM et formules neutralisées, moyenne à partir de 5 notes, rendu noté fermé puis rouvert par l'enseignant, archive ZIP, rappel seulement aux étudiants qui n'ont rien rendu, verrouillage des groupes, plafond de 2 Go par cours et alerte de stockage, feature flag désactivé).

## Checklist avant fusion

- [ ] `docker compose up -d --build` sans erreur, http://localhost:3000 s'ouvre
- [ ] Sections 0 à 9, 11 à 20 : comportements ✅ constatés
- [ ] `dotnet test` vert ; `npm test` et `npm run build` (dans `web/`) sans erreur
