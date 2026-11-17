# Tests manuels — FSM Hub API

Ce guide permet de vérifier à la main chaque fonctionnalité avant de valider une fusion.
Il suit le même ordre que [`api.http`](../api.http) (VS Code REST Client) et
[`api.rider.http`](../api.rider.http) (Rider / IntelliJ). Les numéros d'étape (1.4, 7.6…) sont les mêmes partout.

> **Règle :** chaque nouvelle étape du projet ajoute ses cas ici et dans `api.http`, puis régénère
> `api.rider.http` (`scripts/generate-rider-http.ps1`). Voir [Mettre ce guide à jour](#mettre-ce-guide-à-jour).

Dernière mise à jour : branche `feature/edupage-sync-suite` (auth, classes, synchro EduPage, rattachement
même année, occupation des salles sous feature flag).

---

## Préparer l'environnement

| Outil | URL |
|---|---|
| Swagger | http://localhost:8080/swagger (API lancée par `docker compose`) — http://localhost:5080/swagger avec `dotnet run` |
| Mailpit (e-mails) | http://localhost:8025 |
| Santé | http://localhost:8080/health |

```powershell
docker compose up -d --build                                              # première fois / après un changement de code
powershell -ExecutionPolicy Bypass -File scripts/reset-local.ps1          # base, Redis et Mailpit vidés
powershell -ExecutionPolicy Bypass -File scripts/seed-test-accounts.ps1   # classes + comptes de test
```

- **`reset-local.ps1`** arrête l'API, supprime puis recrée la base PostgreSQL, vide Redis et Mailpit,
  puis redémarre l'API (migrations + admin initial). Avec `dotnet run` : arrêter `dotnet run`, lancer
  `reset-local.ps1 -NoApi`, relancer `dotnet run`. **Uniquement pour l'environnement local.**
- **`seed-test-accounts.ps1`** passe uniquement par l'API et Mailpit (vraie inscription, vrai code e-mail,
  vraie invitation). Options : `-ApiUrl http://localhost:5080`, `-Password`, `-AdminPassword`.
  Relancé sur une base déjà remplie, il saute les comptes existants.
- Sous Linux / macOS : `pwsh scripts/reset-local.ps1` (PowerShell 7).

### Comptes créés par le seed

| Compte | E-mail | Mot de passe | État |
|---|---|---|---|
| Admin | `admin@fsmhub.local` | `Admin-test-123` | mot de passe initial déjà changé par le seed |
| Enseignant | `enseignant@example.com` | `Test-1234` | invitation acceptée |
| Délégué | `delegue@example.com` | `Test-1234` | vérifié (par l'admin), classe LEEA1ATD1TP1 |
| Étudiant vérifié | `etudiant.verifie@example.com` | `Test-1234` | vérifié par code, adresse universitaire `etudiant.verifie@fsm.u-monastir.tn`, LEEA1ATD1TP1 |
| Étudiant non vérifié | `etudiant.nonverifie@example.com` | `Test-1234` | LEEA1ATD1TP1 |
| Autre classe | `etudiant.autreclasse@example.com` | `Test-1234` | non vérifié, LEEA1ATD1TP2 (pour le test du délégué) |

Classes importées (année EduPage 2026, identifiants EduPage réels) : `LEEA1ATD1TP1`, `LEEA1ATD1TP2`,
`LEEA1ATD2TP3`, `MPSD1-pinfo`, `MPSD1-pmaths`.

### Utiliser Swagger

1. Exécuter une requête de connexion (`POST /api/auth/login`), copier `accessToken` de la réponse.
2. Bouton **Authorize** (cadenas) → schéma **Bearer** → coller le token **seul** (sans « Bearer ») → Authorize.
3. Le token dure 15 min. Pour changer d'utilisateur : **Logout** dans la fenêtre Authorize, puis coller l'autre token.
4. Le cookie de refresh `fsmhub_refresh` (HttpOnly, chemin `/api/auth`) est stocké par le navigateur :
   `POST /api/auth/refresh` et `POST /api/auth/logout` marchent directement depuis Swagger.

Les erreurs sont au format Problem Details ; le champ **`code`** est stable (c'est lui que le frontend lit) :

```json
{ "title": "invalid_credentials", "status": 401, "detail": "E-mail ou mot de passe incorrect.", "code": "invalid_credentials" }
```

Les erreurs de validation renvoient `400`, `"code": "validation_failed"` et le détail par champ dans `errors`.

### Lire un e-mail dans Mailpit

Ouvrir http://localhost:8025 → le message le plus récent est en haut → le code à 6 chiffres est en gros
dans le corps (le lien d'invitation contient `?token=…`). L'envoi est asynchrone : 1 à 2 s de délai.

### Avec api.http / api.rider.http

Exécuter les requêtes de haut en bas. Les tokens et les identifiants (classes, utilisateurs) sont repris
automatiquement des réponses précédentes. Seuls les **codes reçus par e-mail** sont à recopier dans les
variables en haut du fichier (`@uniCode`, `@resetCode`, `@resetUniCode`, `@invitationToken`).
Pour rejouer les sections 1 à 5 sans reset : incrémenter `@suffix`.

---

## 0. Santé et arbre des classes

| # | Requête | Attendu |
|---|---|---|
| 0.1 | `GET /health` | `200 Healthy` |
| 0.2 | `GET /api/groups/tree` (anonyme) | `200`, programmes `LEEA` (niveau 1, TD1 : TP1 et TP2 ; TD2 : TP3) et `MPSD` (niveau 1, sections `info` et `maths`, `td: null`) |

Noter les `groupId` de **LEEA1ATD1TP1**, **LEEA1ATD1TP2** et **LEEA1ATD2TP3** (utilisés plus bas).

## A. Admin initial (uniquement juste après `reset-local.ps1`, avant le seed)

| # | Requête | Corps | Attendu |
|---|---|---|---|
| A.1 | `POST /api/auth/login` | `{ "email": "admin@fsmhub.local", "password": "Admin-dev-123" }` | `200`, `user.mustChangePassword: true` |
| A.2 | `GET /api/admin/users` (token A.1) | — | `403` : tant que le mot de passe n'est pas changé, seules `/me`, `password/change`, `PUT /me/group` et `logout-all` sont permises |
| A.3 | `POST /api/auth/password/change` (token A.1) | voir ci-dessous | `200`, nouveaux tokens, `mustChangePassword: false` |

```json
{ "currentPassword": "Admin-dev-123", "newPassword": "Admin-test-123", "confirmPassword": "Admin-test-123" }
```

Avec le nouveau token, `GET /api/admin/users` → `200`. (Le mot de passe initial est `BOOTSTRAP_ADMIN_PASSWORD` du `.env`.)

## 1. Inscription

Corps de base (remplacer `groupId` par celui de LEEA1ATD1TP1) :

```json
{
  "firstName": "Sami", "lastName": "Nouveau", "email": "nouveau1@example.com",
  "password": "Test-1234", "confirmPassword": "Test-1234",
  "groupId": "<id LEEA1ATD1TP1>"
}
```

| # | Variante | Attendu |
|---|---|---|
| 1.1 | `"email": "nouveau1@fsm.u-monastir.tn"` | `400 validation_failed` (l'adresse universitaire ne peut pas être l'e-mail personnel) |
| 1.2 | `"confirmPassword": "autre-chose"` | `400 validation_failed` |
| 1.3 | `"groupId": "00000000-0000-0000-0000-000000000001"` | `400 invalid_group` |
| 1.4 | corps de base | `201`, `user.role: "Etudiant"`, `user.isVerified: false`, cookie `fsmhub_refresh` posé (l'inscription connecte directement) |
| 1.5 | même corps une 2e fois | `409 email_taken` |
| 1.6 | `GET /api/auth/me` (token 1.4) | `200`, `group.fullName: "LEEA1ATD1TP1"`, `canChangeGroup: true` |

## 2. Vérification par l'adresse universitaire

Avec le token de 1.4.

| # | Requête | Corps | Attendu |
|---|---|---|---|
| 2.1 | `POST /api/verification/university-email` | `{ "universityEmail": "nouveau1@example.com" }` | `400 validation_failed` (doit finir par `@fsm.u-monastir.tn`) |
| 2.2 | idem | `{ "universityEmail": "nouveau1@fsm.u-monastir.tn" }` | `202 { expiresAt (+15 min), resendAvailableAt (+60 s) }` ; e-mail « votre code de vérification » dans Mailpit |
| 2.3 | idem, tout de suite | même corps | `429 code_resend_too_soon` |
| 2.4 | `POST /api/verification/university-email/confirm` | `{ "code": "999999" }` | `400 invalid_code`, `remainingAttempts: 4` (5 essais max → `code_attempts_exceeded`) |
| 2.5 | idem | `{ "code": "<code Mailpit>" }` | `200`, **nouveaux tokens**, `user.isVerified: true`, `verificationMethod: "UniversityEmail"` |
| 2.6 | `GET /api/auth/me` (token 2.5) | — | `universityEmail: "nouveau1@fsm.u-monastir.tn"` |

## 3. Connexion

| # | Corps de `POST /api/auth/login` | Attendu |
|---|---|---|
| 3.1 | `{ "email": "nouveau1@example.com", "password": "mauvais-mdp" }` | `401 invalid_credentials` ; au 5e échec en 15 min → `429 too_many_login_attempts` |
| 3.2 | `{ "email": "nouveau1@fsm.u-monastir.tn", "password": "Test-1234" }` | `401 invalid_credentials` (on se connecte avec l'e-mail personnel) |
| 3.3 | `{ "email": "nouveau1@example.com", "password": "Test-1234" }` | `200 { accessToken, accessTokenExpiresAt, user }` + cookie |
| 3.4 | `GET /api/auth/me` sans token | `401` |

## 4. Refresh et déconnexion

Le cookie est envoyé automatiquement (Swagger, REST Client, Rider).

| # | Requête | Attendu |
|---|---|---|
| 4.1 | `POST /api/auth/refresh` | `200`, nouvel `accessToken` ; le cookie est remplacé (rotation) |
| 4.2 | `GET /api/auth/me` avec ce token | `200` |
| 4.3 | `POST /api/auth/logout` | `204`, cookie effacé |
| 4.4 | `POST /api/auth/refresh` | `401 invalid_refresh_token` |
| 4.5 | se reconnecter (3.3), puis `POST /api/auth/logout-all` avec le token | `204` : toutes les sessions de l'utilisateur sont révoquées |
| 4.6 | `POST /api/auth/refresh` | `401 invalid_refresh_token` |

## 5. Mot de passe oublié

| # | Requête | Corps | Attendu |
|---|---|---|---|
| 5.1 | `POST /api/auth/password/forgot` | `{ "email": "personne@example.com" }` | `202` et **aucun** e-mail (ne révèle pas si le compte existe) |
| 5.2 | idem | `{ "email": "nouveau1@example.com" }` | `202`, e-mail « réinitialisation du mot de passe » (code valable 1 h) |
| 5.3 | `POST /api/auth/password/reset` | corps ci-dessous avec `"code": "999999"` | `400 invalid_or_expired_code` |
| 5.4 | idem | corps ci-dessous avec le code Mailpit | `204` ; toutes les sessions sont révoquées |
| 5.5 | login avec `Test-1234` puis `Nouveau-1234` | — | `401`, puis `200` |
| 5.6 | `POST /api/auth/password/forgot` (**60 s après 5.2**) | `{ "email": "nouveau1@fsm.u-monastir.tn" }` | `202`, code envoyé à l'adresse **universitaire** vérifiée |
| 5.7 | `POST /api/auth/password/reset` | `"email": "nouveau1@fsm.u-monastir.tn"`, `"newPassword": "Test-1234"` | `204` (retour à `Test-1234` pour la suite) |

```json
{ "email": "nouveau1@example.com", "code": "123456", "newPassword": "Nouveau-1234", "confirmPassword": "Nouveau-1234" }
```

> Une 2e demande dans les 60 s répond aussi `202` mais n'envoie rien (anti-spam, 10 codes / jour max).

## 6. Admin

Connexion : `{ "email": "admin@fsmhub.local", "password": "Admin-test-123" }` → Authorize.

| # | Requête | Attendu |
|---|---|---|
| 6.1 | login admin | `200`, `role: "Admin"` |
| 6.2 | `GET /api/admin/users?pageSize=50` | `200 { items, page, pageSize, totalCount }` |
| 6.3 | `GET /api/admin/users?role=Etudiant&verified=false` | uniquement les étudiants non vérifiés |
| 6.4 | `GET /api/admin/users?search=etudiant.nonverifie` puis `search=etudiant.autreclasse` | noter les deux `id` |
| 6.5 | `POST /api/admin/users` — `{ "firstName": "Hela", "lastName": "Prof", "email": "prof1@example.com", "role": "Enseignant" }` | `201`, `status: "PendingInvitation"` ; e-mail « activez votre compte » avec un lien `…/invitation?token=…` |
| 6.6 | idem avec `"role": "Etudiant"` | `400 validation_failed` (invitation = Enseignant ou Admin seulement) |
| 6.7 | `POST /api/invitations/accept` (anonyme) — `{ "token": "<token du lien>", "password": "Test-1234", "confirmPassword": "Test-1234" }` | `204` ; une 2e fois → `400 invalid_invitation` (lien à usage unique, 7 jours) |
| 6.8 | login `prof1@example.com` / `Test-1234` | `200`, `role: "Enseignant"` |
| 6.9 | `POST /api/admin/users/{id non vérifié}/suspend` | `204` (ses sessions sont révoquées) |
| 6.10 | login `etudiant.nonverifie@example.com` | `403 account_suspended` |
| 6.11 | `POST /api/admin/users/{id}/reactivate` | `204`, la connexion refonctionne |
| 6.12 | `GET /api/admin/users` avec le token d'un étudiant | `403` |

Autres actions disponibles : `POST /api/admin/users/{id}/verify` (valider un étudiant → `200`, 2e fois `409 already_verified`),
`POST /api/admin/users/{id}/invitation` (renvoyer l'invitation), `PUT /api/admin/users/{id}/role` `{ "role": "Delegue" }`
(seulement Etudiant ↔ Delegue, sinon `400`), suspendre son propre compte → `400 cannot_suspend_self`.

## 7. Délégué

Connexion `delegue@example.com` / `Test-1234` (`role: "Delegue"`, `isVerified: true`).

| # | Requête | Attendu |
|---|---|---|
| 7.2 | `GET /api/delegate/students` | `200`, uniquement LEEA1ATD1TP1 (Nonverifie, Verifiee, Nouveau…), **pas** Autreclasse, sans e-mail |
| 7.3 | `GET /api/delegate/students?groupId=<id LEEA1ATD1TP2>` | même liste : la classe vient toujours du compte du délégué |
| 7.4 | `GET /api/delegate/students?verified=false` | seulement les non vérifiés |
| 7.5 | `POST /api/delegate/students/{id nonverifie}/verify` | `200`, `isVerified: true`, `verificationMethod: "Delegate"` ; 2e fois `409 already_verified` |
| 7.6 | `POST /api/delegate/students/{id autreclasse}/verify` | `404 student_not_found` (on ne révèle pas l'existence d'un étudiant d'une autre classe) |
| 7.7 | `GET /api/delegate/students` avec le token d'un simple étudiant | `403` |

## 8. Changement de classe

| # | Requête | Corps | Attendu |
|---|---|---|---|
| 8.1 | login `nouveau1@example.com` | — | `200` |
| 8.2 | `PUT /api/me/group` | `{ "groupId": "00000000-0000-0000-0000-000000000001" }` | `400 invalid_group` |
| 8.3 | idem | `{ "groupId": "<id LEEA1ATD2TP3>" }` | `200`, nouveaux tokens, `user.group.fullName: "LEEA1ATD2TP3"` (libre pendant 24 h après l'inscription) |
| 8.4 | idem avec le token du **délégué** | `{ "groupId": "<id LEEA1ATD1TP2>" }` | `200`, `user.role: "Etudiant"` : changer de classe fait perdre le rôle de délégué |
| 8.5 | `GET /api/delegate/students` avec les tokens de 8.4 | — | `403` |
| 8.6 | admin : `PUT /api/admin/users/{id délégué}/role` | `{ "role": "Delegue" }` | `204` (effectif au prochain login / refresh) |

> Non testable à la main sans attendre : 1 changement / 30 jours après les 24 h libres (`409 group_change_too_soon`
> avec `nextAllowedAt`) — couvert par les tests automatiques (`GroupChangePolicyTests`).

## 9. Synchronisation des classes

En-tête de la clé d'API (valeur locale, son SHA-256 est dans `.env`) : `X-Api-Key: dev-group-sync-key`.
Dans Swagger : Authorize → **ApiKey**. Les mêmes routes acceptent aussi le token admin.

| # | Requête | Attendu |
|---|---|---|
| 9.1 | `GET /api/admin/groups/sync-status` (admin) | `200 { lastRun, lastSuccessfulRun }` |
| 9.2 | `POST /api/admin/groups/sync` avec **une seule** classe (corps A) | `409 sync_guard_triggered` : moins de 50 % des classes actives reçues, **rien** n'est modifié, un run en échec est enregistré |
| 9.3 | idem avec `X-Api-Key: mauvaise-cle` | `401` |
| 9.4 | `POST /api/admin/groups/sync` corps B (TP2 change d'identifiant EduPage, TP3 disparaît) | `200`, `studentsReassigned: 2`, `reassignedGroups: ["LEEA1ATD1TP2 (ancien id) → LEEA1ATD1TP2 (nouvel id)"]`, `groupsWithoutReplacement: ["LEEA1ATD2TP3 (id)"]`, `studentsFlaggedForReselection: 1` |
| 9.5 | `GET /api/auth/me` de `nouveau1` (placé en TP3 en 8.3) | `mustReselectGroup: true` ; les étudiants de TP2 (Autreclasse, le délégué) ont été rattachés **sans rien faire** |
| 9.6 | `POST /api/admin/edupage/sync` (admin, Internet, ≤ 60 s) | `200`, `received ≈ 199`, classes créées / réactivées ; `502 edupage_unavailable` si EduPage est injoignable ou trop lent (rien n'est modifié : réessayer plus tard) ; `409 sync_in_progress` si une synchro tourne déjà |
| 9.7 | `GET /api/groups/tree` | `MPSD` niveau 1 avec sections `info` et `maths` ; **pas** de `RECHERCHE` (exclue par `Groups:ExcludedNames`, mais gardée en base) |
| 9.8 | `GET /api/admin/groups/sync-runs?limit=10` | historique : le refus du garde-fou, l'import manuel et la synchro EduPage |
| 9.9 | `GET /api/rooms/free?day=0&period=1` | `404 feature_disabled` (occupation des salles désactivée par défaut) |

Corps A (garde-fou) :

```json
{ "edupageYear": 2026, "groups": [ { "edupageId": "-1111", "name": "LEEA1ATD1TP1" } ] }
```

Corps B (même année, rattachement automatique) :

```json
{
  "edupageYear": 2026,
  "groups": [
    { "edupageId": "-1111",  "name": "LEEA1ATD1TP1" },
    { "edupageId": "-91112", "name": "LEEA1ATD1TP2" },
    { "edupageId": "-957",   "name": "MPSD1-pinfo" },
    { "edupageId": "-958",   "name": "MPSD1-pmaths" }
  ]
}
```

> 9.2 et 9.4 supposent les 5 classes du seed : après une synchro EduPage complète (≈ 199 classes actives),
> un import de 4 classes est bloqué par le garde-fou. Refaire `reset-local.ps1` + seed pour les rejouer.
> La journalisation du rattachement est visible avec `docker compose logs api | Select-String "Rattachement automatique"`.

**Occupation des salles (flag activé)** : mettre `ROOM_OCCUPANCY_ENABLED=true` dans `.env`, puis
`docker compose up -d api`, lancer 9.6 (la synchro enregistre l'occupation), puis `GET /api/rooms`
(salles, jours, périodes et leurs index) et `GET /api/rooms/free?day=<index>&period=<index>` → `200`.
Remettre `false` ensuite.

## 10. Nouvelle année universitaire (en dernier)

| # | Requête | Attendu |
|---|---|---|
| 10.1 | admin : `POST /api/admin/academic-year/reset-groups` | `200 { affectedStudents }` (tous les étudiants et délégués) |
| 10.2 | login `etudiant.verifie@example.com` | `user.mustReselectGroup: true` |
| 10.3 | `POST /api/verification/university-email` avec ce token | `403` : compte incomplet, seules `/me`, `PUT /me/group`, `password/change` et `logout-all` sont permises |
| 10.4 | `PUT /api/me/group` `{ "groupId": "<id LEEA1ATD1TP1>" }` | `200`, `mustReselectGroup: false` (sans limite des 30 jours) |

> Nouvelle année **automatique** (la synchro EduPage voit une année plus récente) : couverte par
> `AcademicYearDetectionTests` ; visible dans `sync-status` (`academicYearChanged`, `previousEdupageYear`)
> et dans les logs (`NOUVELLE ANNÉE UNIVERSITAIRE EduPage détectée`).

## 11. Redis en panne (fail-open)

| # | Action | Attendu |
|---|---|---|
| 11.1 | `docker compose stop redis` | — |
| 11.2 | `GET /health` | `503 Unhealthy` (Redis injoignable) — l'API, elle, continue de répondre |
| 11.3 | login, refresh, `GET /api/auth/me` | fonctionnent quand même (anti-bruteforce et anti-spam désactivés le temps de la panne, avertissements dans les logs) |
| 11.4 | `docker compose start redis` | `/health` redevient `Healthy` |

---

## Couvert uniquement par les tests automatiques

`dotnet test` (Docker requis, Testcontainers) : délai de 30 jours entre deux changements de classe,
réutilisation d'un refresh token volé (révoque toute la session), expiration de session (30 j glissants,
90 j max), synchro nocturne (heure, 3 essais, verrou Redis), nouvelle année automatique, migrations sur une
base existante.

## Checklist avant fusion

- [ ] `reset-local.ps1` puis `seed-test-accounts.ps1` sans erreur
- [ ] Sections 0 à 10 : tous les résultats attendus obtenus
- [ ] Mailpit : codes de vérification, de réinitialisation et invitation reçus et lisibles
- [ ] Section 11 (Redis en panne) si l'étape touche à l'authentification ou à Redis
- [ ] `dotnet test` vert

## Mettre ce guide à jour

À la fin de chaque étape du projet :

1. ajouter une section ici (requêtes, corps JSON, résultats attendus) et compléter la checklist ;
2. ajouter les mêmes requêtes dans `api.http`, au même numéro ;
3. régénérer la version Rider : `powershell -ExecutionPolicy Bypass -File scripts/generate-rider-http.ps1` ;
4. si de nouveaux comptes ou données sont nécessaires, compléter `scripts/seed-test-accounts.ps1`.
