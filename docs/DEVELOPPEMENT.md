# myFSM — documentation de développement

Documentation technique du projet : stack, structure, lancement local, configuration, sécurité,
synchronisation EduPage, notifications et Classroom. La présentation générale est dans le
[README](../README.md).

## Modules

Monolithe modulaire : un projet, un schéma PostgreSQL et un historique de migrations par module
(`src/Modules`).

| Module | Rôle |
|---|---|
| Identity | inscription, vérification étudiant FSM, connexion JWT et refresh tokens, rôles, mot de passe oublié, invitations |
| Groups | classes importées d'EduPage (filière, niveau, TD, TP) |
| Timetable | synchronisation EduPage, emplois du temps, salles libres |
| Announcements | annonces ciblées (classe, niveau, filière, faculté), modération |
| Resources | ressources partagées par matière (cours, résumés, TD, examens), modération |
| Communities | clubs et groupes, publications, événements |
| Network | profils, connexions, publications du réseau |
| Interactions | commentaires et signalements, file de modération des commentaires |
| Search | recherche globale |
| Notifications | cloche, temps réel (SignalR), push Web (PWA) |
| Classroom | cours, supports, devoirs, rendus et notes (feature flag) |
| Traffic | blocage des robots et des IA, limites de débit, journal des visites |

## Stack

| Besoin | Choix |
|---|---|
| API | ASP.NET Core **.NET 10 LTS**, Minimal APIs, ProblemDetails (RFC 9457) |
| Données | PostgreSQL 17 + EF Core 10 (Npgsql), un schéma et un historique de migrations par module |
| Cache / anti-abus | Redis 7 (StackExchange.Redis) |
| Fichiers | S3-compatible via AWSSDK.S3 — RustFS en local, Cloudflare R2 en prod (prévu, pas encore utilisé) |
| E-mails | MailKit (SMTP) — Mailpit en local |
| Temps réel | SignalR (enregistré, aucun hub pour l'instant ; futurs hubs sous `/hubs/*`) |
| Validation | FluentValidation (messages en français) |
| Doc | OpenAPI natif .NET 10 (`/openapi/v1.json`) + Swagger UI (`/swagger`) |
| Tests | xUnit v3, Testcontainers (PostgreSQL + Redis), NetArchTest |

## Structure

```
src/
  Host/FsmHub.Api/                 point d'entrée : Program.cs, OpenAPI, CORS, rate limiting, health checks
  BuildingBlocks/
    FsmHub.SharedKernel/           Result/Error, noms des claims, policies et rôles, abstractions
    FsmHub.Infrastructure/         e-mail (file + MailKit), Redis, S3, clé d'API, validation HTTP
  Modules/
    Identity/FsmHub.Modules.Identity/            Domain/ Application/ Infrastructure/ Api/
    Identity/FsmHub.Modules.Identity.Contracts/  IUserDirectory (pour les futurs modules)
    Groups/FsmHub.Modules.Groups/                Domain/ Application/ Infrastructure/ Api/
    Groups/FsmHub.Modules.Groups.Contracts/      IGroupLookup (Identity), IGroupImporter (Timetable)
    Timetable/FsmHub.Modules.Timetable/          client EduPage, synchronisation nocturne
    Announcements/ Classroom/ Communities/ Interactions/ Network/ Notifications/ Resources/ Search/ Traffic/
                                                 même découpage (Domain/ Application/ Infrastructure/ Api/, .Contracts si besoin)
web/                         frontend React + TypeScript (PWA), servi par nginx en Docker
mobile/                      application Flutter (Android, iOS), voir mobile/README.md
scripts/                     remise à zéro locale, comptes de test, clés VAPID, base GeoIP
tests/
  fixtures/edupage/          réponses EduPage brutes (voir son README)
  FsmHub.UnitTests/          parseur de classes (sur les 199 vrais noms), règles de compte, codes,
                             sessions, client EduPage, planification
  FsmHub.IntegrationTests/   parcours complets sur vrais PostgreSQL + Redis, garde-fou EduPage, Redis en panne
  FsmHub.ArchitectureTests/  frontières entre couches et modules
```

Règles d'architecture (vérifiées par les tests) : `Domain` ne dépend de rien de technique,
`Application` ne dépend ni de l'infrastructure ni de l'API, un module ne voit d'un autre que son
projet `.Contracts`. Chaque module a son `DbContext` et son schéma (`identity`, `groups`) ; la clé
étrangère `identity.users.group_id → groups.student_groups.id` est quand même posée en base.

## Lancer en local

Prérequis : **.NET SDK 10** (`dotnet --version` ≥ 10.0.404) et **Docker**.

### Option A — tout dans Docker

```bash
cp .env.example .env          # adapter les secrets
docker compose up -d --build
```

| Service | URL |
|---|---|
| **Application web (PWA)** | **http://localhost:3000** |
| API / Swagger | http://localhost:8080/swagger |
| Mailpit (e-mails reçus, si aucun SMTP réel dans `.env`) | http://localhost:8025 |
| Console S3 (RustFS) | http://localhost:9001 (identifiants `S3_ACCESS_KEY` / `S3_SECRET_KEY`) |
| Santé | http://localhost:8080/health |

### Option B — API avec `dotnet run`, dépendances dans Docker

```bash
docker compose up -d postgres redis s3 s3-init mailpit
dotnet run --project src/Host/FsmHub.Api        # http://localhost:5080/swagger
```

`appsettings.Development.json` pointe vers ces services et contient des **valeurs de dev
uniquement** (aucun secret réel). Les migrations sont appliquées au démarrage
(`Database__MigrateOnStartup=true`) et un admin initial est créé :
`admin@fsmhub.local` / `Admin-dev-123`.

Pour importer les vraies classes depuis EduPage (la synchronisation nocturne est désactivée en local) :
connectez-vous en admin sur http://localhost:3000, changez le mot de passe demandé, puis
**Synchro → Synchroniser depuis EduPage**.

### Frontend (`web/`)

React + Vite + TypeScript, PWA installable et responsive, React Router, TanStack Query. Le client API est
**généré depuis l'OpenAPI du backend** : `web/openapi/v1.json` → `src/api/schema.d.ts` (openapi-typescript),
appelé avec `openapi-fetch`. En Docker, nginx sert l'application et relaie `/api` vers le backend
(même origine : le cookie de refresh HttpOnly fonctionne sans CORS).

```bash
cd web
npm install
npm run dev        # http://localhost:3000, /api relayé vers http://localhost:8080 (API_URL pour changer)
npm run api:pull   # après un changement d'API : récupère l'OpenAPI de l'API lancée et régénère le client
npm run build      # régénère le client, vérifie les types, construit la PWA
```

L'access token reste en mémoire (jamais dans le stockage du navigateur) ; au chargement de la page et sur
un 401, la session est renouvelée par `POST /api/auth/refresh` (cookie), un seul refresh à la fois.

### Premier admin (Bootstrap)

Au premier démarrage, s'il n'existe aucun admin, `Bootstrap__AdminEmail` / `Bootstrap__AdminPassword`
créent un compte admin **obligé de changer son mot de passe** : tant que ce n'est pas fait, seuls
`/api/auth/me`, `/api/auth/password/change` et les déconnexions répondent (403 ailleurs).

> **Après la première connexion, retirez les variables `Bootstrap__*`** de l'environnement (ou du
> `.env`) et redémarrez : elles ne servent plus à rien et le mot de passe initial ne doit pas rester
> stocké. (Elles sont sans effet tant qu'un admin existe, mais ne les laissez pas traîner.)

### Image Docker multi-architecture

```bash
docker buildx build --platform linux/amd64,linux/arm64 -t <registre>/fsmhub-api:<tag> --push .
```

Le SDK compile nativement pour l'architecture cible (`-a $TARGETARCH`), sans émulation.
Image finale : `mcr.microsoft.com/dotnet/aspnet:10.0`, utilisateur non-root, port 8080.

## Tests

```bash
dotnet test --solution FsmHub.slnx                       # tout (Docker requis pour l'intégration)
dotnet test --project tests/FsmHub.UnitTests             # unitaires seulement
```

Les tests d'intégration démarrent PostgreSQL et Redis avec Testcontainers, lancent l'API complète
(`WebApplicationFactory`) et capturent les e-mails pour y lire les codes. Ils couvrent :
inscription → vérification → connexion → refresh (rotation et détection de rejeu) → logout ;
message identique e-mail inconnu / mauvais mot de passe ; blocage après 5 échecs ; mot de passe
oublié via l'adresse universitaire ; **un délégué ne peut ni voir ni valider un étudiant d'une autre
classe** ; changement de classe avec nouveaux tokens ; blocage « nouvelle année universitaire ».

### Tests manuels

Dans l'application web (http://localhost:3000), scénario par fonctionnalité et résultats attendus :
[`docs/TESTS-MANUELS.md`](TESTS-MANUELS.md).

```powershell
powershell -ExecutionPolicy Bypass -File scripts/reset-local.ps1          # base locale, Redis et Mailpit à zéro
powershell -ExecutionPolicy Bypass -File scripts/seed-test-accounts.ps1   # classes + comptes de test
```

## Migrations

```bash
dotnet tool restore
# Groups
dotnet ef migrations add <Nom> --project src/Modules/Groups/FsmHub.Modules.Groups \
  --startup-project src/Modules/Groups/FsmHub.Modules.Groups --context GroupsDbContext --output-dir Infrastructure/Migrations
# Identity
dotnet ef migrations add <Nom> --project src/Modules/Identity/FsmHub.Modules.Identity \
  --startup-project src/Modules/Identity/FsmHub.Modules.Identity --context IdentityDbContext --output-dir Infrastructure/Persistence/Migrations
```

Ordre d'application : Groups puis Identity (fait automatiquement au démarrage si activé).
En production, préférer un script SQL relu : `dotnet ef migrations script --idempotent ...`.

## Variables d'environnement

Format ASP.NET Core : `Section__Clé`. Les secrets ne sont jamais dans le code ; les options
obligatoires sont validées au démarrage (l'API refuse de démarrer si elles manquent).

| Variable | Obligatoire | Description |
|---|---|---|
| `ConnectionStrings__Postgres` | oui | Chaîne Npgsql |
| `ConnectionStrings__Redis` | oui | ex : `redis:6379,password=...` |
| `Jwt__SigningKey` | oui | Secret HMAC-SHA256, ≥ 32 caractères |
| `Jwt__Issuer` / `Jwt__Audience` | non | défaut `fsmhub-api` / `fsmhub` |
| `Security__CodeHashKey` | oui | Clé HMAC des codes à 6 chiffres, ≥ 32 caractères |
| `Auth__AccessTokenMinutes` | non | défaut 15 |
| `Auth__RefreshTokenDays` | non | durée glissante d'une session, défaut 30 |
| `Auth__SessionMaxDays` | non | durée de vie absolue d'une session, défaut 90 |
| `Auth__RefreshCookie__Domain` | prod | ex : `.fsmhub.tn` (partagé entre `fsmhub.tn` et `api.fsmhub.tn`) |
| `Auth__RefreshCookie__Secure` | non | défaut `true` (mettre `false` uniquement en http local) |
| `Auth__RefreshCookie__Name` / `__Path` | non | défaut `fsmhub_refresh` / `/api/auth` |
| `Cors__AllowedOrigins__0`, `__1`… | prod | origines du frontend, ex : `https://fsmhub.tn` |
| `Frontend__BaseUrl` | oui | utilisé dans les liens d'invitation |
| `Smtp__Host`, `Smtp__Port` | oui | serveur SMTP |
| `Smtp__Security` | non | `None`, `StartTls` (défaut), `SslOnConnect`… |
| `Smtp__Username`, `Smtp__Password` | selon SMTP | Gmail : mot de passe d'application. En Docker : `SMTP_*` dans `.env` (voir `.env.example`) |
| `Smtp__FromAddress`, `Smtp__FromName` | oui / non | expéditeur |
| `Storage__ServiceUrl` | quand utilisé | ex : `https://<compte>.r2.cloudflarestorage.com` |
| `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Bucket` | quand utilisé | |
| `Storage__PublicUrl` | ressources | adresse du stockage vue par le navigateur, pour signer les URL d'aperçu / téléchargement (local : `http://localhost:9000`, en Docker : `STORAGE_PUBLIC_URL`) |
| `Storage__Region`, `Storage__ForcePathStyle` | non | R2 : `auto` / `false` ; local : `us-east-1` / `true` |
| `ApiKeys__Keys__GroupSync` | pour le scraper | **SHA-256 (hex)** de la clé : `printf '%s' 'cle' \| sha256sum` |
| `LoginThrottle__MaxFailuresPerEmail` / `__MaxFailuresPerIp` / `__WindowMinutes` | non | défaut 5 / 30 / 15 |
| `RateLimiting__Auth__PermitLimit` / `__WindowSeconds` | non | requêtes par IP sur les routes d'auth, défaut 60 / 60 s |
| `ForwardedHeaders__Enabled` | derrière un proxy | `true` pour lire l'IP réelle (`X-Forwarded-For`) |
| `ForwardedHeaders__KnownProxies__0` | recommandé | IP du reverse proxy de confiance |
| `Database__MigrateOnStartup` | non | applique les migrations au démarrage |
| `OpenApi__Enabled` | non | expose `/openapi/v1.json` et `/swagger` (défaut : en Development) |
| `Bootstrap__AdminEmail`, `Bootstrap__AdminPassword` | 1er démarrage | crée le premier admin s'il n'en existe aucun — **à retirer ensuite** |
| `Groups__ExcludedNames__0`, `__1`… | non | classes exclues de `/api/groups/tree` et non sélectionnables (défaut : `RECHERCHE`) |
| `Timetable__RoomOccupancy__Enabled` | non | feature flag de l'occupation des salles, défaut `false` |
| `EduPage__BaseUrl` | non | défaut `https://fsm.edupage.org/` |
| `EduPage__UserAgent` | non | défaut `FsmHub-Sync/1.0 (+https://fsmhub.tn)` |
| `EduPage__TimeoutSeconds` | non | délai d'une requête EduPage, défaut 60 |
| `EduPage__Sync__Enabled` | non | synchronisation nocturne, défaut `true` (`false` en Development et dans le compose local) |
| `EduPage__Sync__DailyAt` / `__TimeZone` | non | défaut `03:30` / `Africa/Tunis` |
| `EduPage__Sync__Attempts` / `__RetryDelaySeconds` | non | défaut 3 essais espacés de 600 s |
| `Push__VapidPublicKey` / `Push__VapidPrivateKey` | pour le push | clés VAPID (`VAPID_*` dans `.env`), générées **une seule fois** par `scripts/generate-vapid-keys.ps1` ; vides : push désactivé |
| `Push__VapidSubject` | pour le push | contact donné aux services push, ex : `mailto:contact@fsmhub.tn` |
| `Branding__FsmEnabled` | non | logo de la Faculté des Sciences de Monastir (`FSM_BRANDING_ENABLED`, défaut `false` : seulement myFsm et la mention « Projet étudiant, non officiel ») ; à activer seulement avec l'accord de la faculté |
| `Classroom__Enabled` | non | Classroom (`CLASSROOM_ENABLED`, défaut `false` : routes en 404 `feature_disabled`) |
| `Classroom__StorageQuotaGb` | non | stockage total pour l'alerte à 80 % (`STORAGE_QUOTA_GB`, défaut 10) |
| `Notifications__BatchSize` | non | destinataires traités par lot (une transaction par lot), défaut 500 |

## Endpoints

Erreurs au format ProblemDetails avec un champ `code` stable (ex : `invalid_credentials`,
`group_change_too_soon`), destiné au frontend. Toute route non marquée « public » exige un access
token (`Authorization: Bearer …`) ; c'est le comportement par défaut (fallback policy).

| Méthode | Route | Accès | Description |
|---|---|---|---|
| POST | `/api/auth/register` | public | Inscription étudiant (non vérifié) ; connecte directement |
| POST | `/api/auth/login` | public | Connexion ; pose le cookie de refresh |
| POST | `/api/auth/refresh` | cookie | Nouvel access token, rotation du refresh token |
| POST | `/api/auth/logout` | cookie | Déconnecte l'appareil courant |
| POST | `/api/auth/logout-all` | connecté* | Déconnecte tous les appareils |
| GET | `/api/auth/me` | connecté* | Profil courant (classe, vérification, prochain changement de classe possible) |
| POST | `/api/auth/password/forgot` | public | Code par e-mail (1 h) ; e-mail perso ou universitaire vérifié ; toujours 202 |
| POST | `/api/auth/password/reset` | public | Nouveau mot de passe ; révoque toutes les sessions |
| POST | `/api/auth/password/change` | connecté* | Change le mot de passe ; déconnecte les autres appareils, nouveaux tokens |
| POST | `/api/verification/university-email` | connecté | Envoie / renvoie le code (15 min, 5 essais, 60 s entre deux envois) |
| POST | `/api/verification/university-email/confirm` | connecté | Valide le code ; renvoie de nouveaux tokens |
| PUT | `/api/me/group` | connecté* | Change de classe ; renvoie de nouveaux tokens |
| POST | `/api/invitations/accept` | public | Active un compte Enseignant / Admin (choix du mot de passe) |
| GET | `/api/groups/tree` | public | Classes actives : filière → niveau → TD → TP |
| POST | `/api/admin/groups/sync` | admin ou `X-Api-Key` | Import manuel d'une liste complète (garde-fou : 409) |
| POST | `/api/admin/edupage/sync` | admin | Récupère tout de suite les classes sur EduPage (409 garde-fou / en cours, 502 EduPage injoignable) |
| GET | `/api/admin/groups/sync-status` | admin | Dernière synchronisation et dernière réussie (date, résultat, compteurs) |
| GET | `/api/admin/groups/sync-runs?limit=` | admin | Historique des synchronisations |
| GET | `/api/delegate/students?verified=` | délégué vérifié | Étudiants de **sa** classe (filtrée côté serveur) |
| POST | `/api/delegate/students/{id}/verify` | délégué vérifié | Valide un étudiant de **sa** classe (404 sinon) |
| GET | `/api/admin/users` | admin | Recherche paginée (`search`, `role`, `status`, `verified`, `groupId`, `page`, `pageSize`) |
| POST | `/api/admin/users` | admin | Crée un Enseignant / Admin + lien d'invitation (7 jours) |
| POST | `/api/admin/users/{id}/invitation` | admin | Renvoie l'invitation |
| PUT | `/api/admin/users/{id}/role` | admin | Etudiant ↔ Delegue |
| POST | `/api/admin/users/{id}/verify` | admin | Valide manuellement n'importe quel étudiant |
| POST | `/api/admin/users/{id}/suspend` / `reactivate` | admin | Suspend (révoque les sessions) / réactive |
| POST | `/api/admin/academic-year/reset-groups` | admin | Nouvelle année : tous les étudiants doivent rechoisir leur classe |
| GET | `/health` | public | PostgreSQL + Redis |

\* accessible même avec un compte incomplet (`mustReselectGroup` ou `mustChangePassword` vrai).
Toutes les autres routes authentifiées renvoient alors 403.

### Règles de compte

- L'e-mail de connexion (inscription, compte créé par l'admin) ne peut pas être une adresse
  `@fsm.u-monastir.tn` : elle sert uniquement à la vérification du statut d'étudiant.
- Un délégué qui change de classe repasse **Etudiant** (l'admin peut le renommer délégué).
  Reconfirmer la même classe ne change rien.

### Policies d'autorisation

| Policy | Règle |
|---|---|
| `Authenticated` (défaut et fallback) | connecté **et** compte complet (classe à jour, mot de passe changé) |
| `AllowIncompleteAccount` | connecté (pour `/me`, choix de classe, changement de mot de passe, logout) |
| `VerifiedUser` | + compte vérifié — à utiliser pour publier, commenter, partager |
| `Delegate` | + vérifié + rôle Delegue |
| `TeacherOrAdmin` | + rôle Enseignant ou Admin |
| `Admin` | + rôle Admin |
| `GroupSync` | rôle Admin **ou** clé d'API `GroupSync` |

## Choix de sécurité

- **Mots de passe** : `PasswordHasher` d'ASP.NET Core Identity (PBKDF2-SHA512, 100 000 itérations),
  rehash automatique si l'algorithme évolue. Vérification factice si l'e-mail est inconnu (même durée de réponse).
- **Codes à 6 chiffres** : HMAC-SHA256 avec une clé serveur (`Security__CodeHashKey`), liés à
  l'utilisateur et à l'usage. Un simple SHA-256 de 1 000 000 valeurs se casse instantanément si la base fuit.
- **Refresh tokens** : 256 bits aléatoires, stockés en SHA-256, une ligne par appareil (`sessions`)
  et un historique de rotation (`refresh_tokens`). Rejouer un token déjà utilisé révoque la session.
  Cookie `HttpOnly`, `Secure`, `SameSite=Lax`, limité au chemin `/api/auth`.
- **Révocation immédiate** : l'access token porte l'id de session (`sid`). Logout, suspension et
  reset ajoutent la session à une liste Redis vérifiée à chaque requête.
- **Redis indisponible = fail-open** : vérification de révocation, compteurs anti force brute,
  délai anti-spam des codes et verrou de synchronisation sont ignorés, avec un avertissement
  `Redis indisponible (…)` dans les logs ; l'application reste utilisable. Ce qui reste garanti
  sans Redis : sessions révoquées en base (le refresh est refusé), codes hashés avec 5 essais
  comptés en base, rate limiter ASP.NET Core (en mémoire), expiration des access tokens (15 min).
  Les délais Redis sont plafonnés à 1 s pour ne pas ralentir les requêtes. `/health` passe à 503.
- **Anti force brute** : 5 échecs / 15 min par e-mail, 30 par IP (NAT du Wi-Fi de la fac), dans Redis,
  plus le rate limiter ASP.NET Core par IP sur les routes d'auth. Envoi de codes : 60 s minimum
  entre deux envois et 10 envois / 24 h par usage (sinon, renvoyer un code remettrait à zéro les 5 essais).
- **Anti-énumération** : même erreur pour e-mail inconnu / mauvais mot de passe, `forgot` toujours 202,
  reset avec message générique.
- **Robots, IA et aspiration** (module Traffic) : chaque requête de l'API et chaque page du site (nginx `auth_request`)
  passe par un contrôle. Robots d'IA (GPTBot, ClaudeBot, CCBot, PerplexityBot, Bytespider, GoogleOther…), outils
  d'aspiration (curl, python-requests, Scrapy, navigateurs automatisés…), robots inconnus et requêtes sans
  User-Agent : **403**. Seuls les robots **Google** passent (`Traffic__AllowedSearchEngines`), et seulement depuis une
  adresse vérifiée par DNS inverse puis direct (`*.googlebot.com`, `*.google.com`) : un faux Googlebot est bloqué.
  nginx refuse aussi tout de suite les robots d'IA connus et limite le débit (30 req/s par IP, 50 connexions).
  `robots.txt` et la balise `noai, noimageai` interdisent l'usage du contenu par les IA.
- **Limites de débit et bannissements** : 300 requêtes/min par IP sans compte, 600/min par compte connecté (plusieurs
  étudiants derrière l'IP du Wi-Fi de la fac ne se gênent pas). 5 dépassements en 10 min sans compte : IP **bannie 1 h**
  (Redis) pour les requêtes API sans compte seulement ; les comptes connectés et les pages du site restent accessibles,
  pour qu'un abus sur une IP partagée ne coupe pas toute la fac. Un robot refusé l'est à chaque requête, sans bannir
  l'adresse (`Traffic__BlockedBeforeBan`, 0 par défaut). Bannissement manuel depuis Administration → Trafic (s'applique
  à tous). `TRAFFIC_TRUSTED_NETWORK` : réseau jamais limité. Redis indisponible : le blocage des robots continue, les
  limites sont suspendues.
- **Journal des visites** : IP réelle (X-Forwarded-For de nginx, réseaux Docker de confiance), pays (base locale DB-IP
  Lite, CC BY 4.0, aucun service en ligne interrogé), méthode, chemin **sans chaîne de requête** (jamais de jeton ni de
  recherche), statut, durée, navigateur, décision, compte. Écrit par lots en arrière-plan, conservé **90 jours**
  (`TRAFFIC_RETENTION_DAYS`) puis effacé automatiquement. Consultable par l'administration seulement.
  En production derrière Caddy : `ForwardedHeaders__ForwardLimit=2` et ne pas publier le port 8080 de l'API.

## Synchronisation des classes depuis EduPage

La page https://fsm.edupage.org/timetable/ est une application React qui charge ses données en
JSON. Le module Timetable appelle directement ces endpoints publics avec `HttpClient` (pas de
parsing HTML, pas de navigateur headless) :

| Endpoint | Rôle |
|---|---|
| `POST /timetable/server/ttviewer.js?__func=getTTViewerData` — `{"__args":[null,<année>],"__gsh":"00000000"}` | liste des emplois du temps publiés (un par semestre, les anciens `hidden`) |
| `POST /timetable/server/regulartt.js?__func=regularttGetData` — `{"__args":[null,"<n°>"],"__gsh":"00000000"}` | contenu d'un emploi du temps : tables `classes`, `classrooms`, `subjects`, `teachers`, `lessons`, `cards`, `periods`, `days`… |

Fonctionnement :

1. Un service d'arrière-plan s'exécute **une fois par nuit** (`EduPage__Sync__DailyAt`, fuseau
   `Africa/Tunis`), jamais sur une requête utilisateur. Verrou Redis : une seule instance à la fois.
2. Il choisit l'emploi du temps visible en vigueur, récupère la table `classes` (id, nom court,
   nom long) : timeout 60 s, 3 essais espacés, User-Agent identifiable.
3. Il appelle **directement** le service d'import du module Groups (`IGroupImporter`, sans HTTP).
4. **Garde-fou** : si la récupération échoue, ou renvoie 0 classe, ou moins de 50 % du nombre de
   classes actives, **rien n'est modifié** (aucune désactivation), une erreur est loggée et l'échec
   est tracé. Le garde-fou s'applique aussi à `POST /api/admin/groups/sync`.
5. Chaque exécution (réussie ou non) est enregistrée dans `groups.sync_runs` et consultable via
   `GET /api/admin/groups/sync-status` et `/sync-runs`.

**Identifiants EduPage** : stables d'un semestre à l'autre dans une même année (160/168 entre S1
et S2 2025-2026), mais **tous recréés à chaque nouvelle année** (base EduPage annuelle). La clé de
synchronisation est donc `(année EduPage, id)` ; à la rentrée, les classes de l'année précédente
sont désactivées et celles de la nouvelle année créées.

**Même année (ex : passage S1 → S2)** : si une classe disparaît et qu'une **nouvelle** classe active
porte exactement le même nom normalisé (casse, espaces, tirets ignorés — un seul candidat), ses
étudiants y sont rattachés automatiquement (sans consommer leur changement mensuel ; un délégué
reste délégué). Sans correspondance (ou plusieurs candidats), seuls les étudiants de cette classe
doivent rechoisir (`must_reselect_group`). Chaque rattachement est loggé (`Rattachement
automatique : …`, avec les identifiants des étudiants) et résumé dans `sync-status`
(`studentsReassigned`, `reassignedGroups`, `groupsWithoutReplacement`).

**Nouvelle année universitaire automatique** : si une synchronisation qui a passé le garde-fou
apporte une année EduPage plus récente que celle des classes actives, « nouvelle année » est
déclenchée automatiquement (tous les étudiants doivent rechoisir leur classe). C'est loggé en
avertissement (`NOUVELLE ANNÉE UNIVERSITAIRE EduPage détectée (2026 → 2027)…`) et visible dans
`sync-status` (`academicYearChanged`, `previousEdupageYear`, `studentsFlaggedForReselection`).

**Formats de noms rencontrés** (emploi du temps n° 20, novembre 2026, 199 classes) :

| Type | Nb | Exemples | Découpage |
|---|---|---|---|
| Licence TD+TP | 75 | `LCEE2TD1TP1`, `LPE3 TD1TP2`, `LEEA1BTD5TP09` | filière, niveau, TD, TP |
| Licence avec section | 77 | `LEEA1ATD1TP1`, `LGLSI3-A-TD1TP1`, `LBDAD1-ATD1TP3` | + section A/B/C |
| Master avec TD/TP | 12 | `MPISI1-TD1-TP1`, `MRSPCM1-TD1TP2` | MP = professionnel, MR = recherche |
| Master sans TD/TP | 17 | `MPITC1`, `MRMA2`, `MRSRAIA1` | filière, niveau |
| Cycle préparatoire | 15 | `MP1-G1`, `PC2-G2` | groupe Gn rangé dans TD |
| Master avec parcours | 2 | `MPSD1-pinfo`, `MPSD1-pmaths` | parcours rangé dans section (`info`, `maths`) |
| **Hors format** | 1 | `RECHERCHE` | stockée sans découpage ; pas une classe d'étudiants : exclue de l'arbre et non sélectionnable (`Groups__ExcludedNames`) |

Les espaces, tirets et la casse sont ignorés. Le nom long (ex : « 1ère Année Mastère Professionnel
– Ingénierie des Systèmes d'Informations ») est conservé dans `display_name`.

## Occupation des salles (feature flag, désactivé)

En attente de l'accord de la faculté (EduPage ne publie pas la vue par salle :
`rights.classrooms = false`). Activation : `Timetable__RoomOccupancy__Enabled=true`.

- **Désactivé (défaut)** : aucune donnée de salle n'est stockée ; `/api/rooms/*` répond
  `404 feature_disabled` (les routes restent dans OpenAPI pour que le client TypeScript soit stable).
- **Activé** : à chaque synchronisation EduPage (même réponse, aucune requête en plus), l'occupation
  est extraite des tables `classrooms`, `periods`, `days`, `weeks`, `cards` et `lessons` (cours de
  2 périodes dédoublés, semaines A/B) et stockée en jsonb dans `timetable.room_occupancy_snapshots`
  (10 derniers conservés, le plus récent en cache mémoire). Si EduPage renvoie 0 salle ou 0 créneau,
  l'instantané précédent est conservé. Un échec ici n'affecte pas la synchronisation des classes.

| Méthode | Route | Accès | Description |
|---|---|---|---|
| GET | `/api/rooms` | connecté (même non vérifié) | Salles, périodes horaires, jours, semaines A/B |
| GET | `/api/rooms/free?day=&period=&week=` | connecté (même non vérifié) | Salles libres ; `day` 0 = lundi, `period` 1 = 08:30, `week` 0 = A / 1 = B (absent = libre les deux semaines) |

## Notifications

Module `Notifications` (schéma `notifications`) : cloche de l'application, temps réel (SignalR) et push
Web (PWA). **Aucun e-mail de notification.**

- **Fan-out en arrière-plan** : chaque module publie un événement (`INotifier`) qui devient un job en base,
  traité par lots de 500 destinataires (`Notifications__BatchSize`) par un worker (`FOR UPDATE SKIP LOCKED`).
  La requête d'origine ne fait qu'insérer le job et n'échoue jamais à cause des notifications (fail-open).
- **Idempotence** : une notification par destinataire et par clé de regroupement (contrainte unique) ; le lot
  enregistre le dernier job appliqué et l'avancement dans la même transaction. Un redémarrage au milieu d'un lot
  ne crée et n'envoie rien deux fois.
- **Regroupement** (« Yasmine et 4 autres ont aimé ta publication »), conservation 90 jours, jamais pour sa propre
  action ni depuis un compte bloqué. Contenu supprimé, masqué ou devenu inaccessible : « Contenu indisponible ».
- **Push** : Web Push standard (RFC 8291 / 8292, VAPID ES256) implémenté avec `System.Security.Cryptography`
  (le paquet NuGet `WebPush` dépend de `Portable.BouncyCastle` 1.9.0, vulnérable). 10 push / heure / compte au plus,
  heures calmes 22:00–07:00 (Tunis, réglables ; une annonce « Importante » publiée pendant ces heures part à leur fin
  si elle est toujours visible), texte neutre pour les groupes secrets, abonnements expirés (404 / 410) supprimés.
- **Temps réel** : hub `/hubs/notifications` (jeton en query string sur `/hubs/*` uniquement, logs d'accès désactivés
  sur ce chemin dans nginx). Connexions fermées immédiatement au « logout partout », à la suspension et au retrait de
  la vérification. Le client repasse en interrogation toutes les 60 s si la connexion tombe.

### Clés VAPID

```powershell
powershell -ExecutionPolicy Bypass -File scripts/generate-vapid-keys.ps1                  # .env local
powershell -ExecutionPolicy Bypass -File scripts/generate-vapid-keys.ps1 -EnvFile .env.production -Subject mailto:contact@fsmhub.tn
```

À générer **une seule fois par environnement**. Le script **refuse d'écraser des clés existantes** :
changer de clés invalide tous les abonnements push (chaque appareil devrait réactiver les notifications).
La clé privée est un secret (jamais versionnée). Sans clés, le push est désactivé ; la cloche et le temps réel
fonctionnent.

| Méthode | Route | Description |
|---|---|---|
| GET | `/api/notifications?unread=&cursor=` | Liste (20 par page), la plus récente d'abord |
| GET | `/api/notifications/unread-count` | Compteur de la cloche |
| POST | `/api/notifications/{id}/open` | Marque comme lue, renvoie le lien (ou `unavailable`) |
| POST | `/api/notifications/read-all` | Tout marquer comme lu |
| DELETE | `/api/notifications/{id}` | Retirer une notification |
| GET / PUT | `/api/notifications/settings` | Mode par catégorie (push / appli / désactivé ; Compte et Modération non désactivables), heures calmes |
| GET / PUT / DELETE | `/api/notifications/mutes[/{key}]` | Couper un club (`club:`), un groupe (`group:`), une publication (`post:`, `cpost:`) |
| GET | `/api/push/key` | Clé publique VAPID |
| GET / POST | `/api/push/subscriptions` | Appareils abonnés / abonner cet appareil |
| POST | `/api/push/subscriptions/remove` · DELETE `/api/push/subscriptions/{id}` | Désabonner |

## Classroom (feature flag, pilote)

Module `Classroom` (schéma `classroom`), activé par `CLASSROOM_ENABLED` (`Classroom__Enabled`, **désactivé par défaut**) :
toutes les routes `/api/classroom/*` répondent alors `404 feature_disabled` (sauf `/api/classroom/me`, qui indique au
frontend s'il doit afficher l'onglet « Cours »).

- **Pilote** : seuls les enseignants autorisés par l'administration créent des cours (Admin → Classroom) ; l'admin peut
  créer un cours pour un enseignant. Co-enseignants : comptes Enseignant uniquement.
- **Inscription calculée, jamais copiée** : étudiants vérifiés des classes du cours, plus les demandes par code d'accès
  acceptées, moins les étudiants retirés. Un changement de classe agit tout seul ; l'ancien cours reste lisible
  (« Anciens cours » : ses rendus et ses notes seulement). Une classe recréée par EduPage est suivie par les cours.
- **Statuts calculés** (à rendre, rendu, rendu en retard, non rendu, noté) avec la date limite applicable (prolongation
  comprise) : une date limite modifiée recalcule tout. Date limite saisie en heure de Tunis ; rendu à l'heure si
  l'horodatage du serveur, tronqué à la seconde, ne dépasse pas la date limite (23:59:59,9 à l'heure, 00:00:00 en retard).
- **Rendus** : PDF, photos assemblées en PDF, DOCX, PPTX, ZIP (jamais ouvert ni décompressé), 25 Mo par fichier, 10
  fichiers et 50 Mo par version. Chaque dépôt crée une version (jamais modifiée) : accusé de réception avec date,
  heure, nom, taille et SHA-256 de chaque fichier stocké. 30 jours après la date limite, les fichiers des versions
  intermédiaires sont supprimés (la version courante et la dernière version à l'heure restent) ; les métadonnées
  restent pour toujours (« fichier non conservé »).
- **Notes** : brouillon puis publiées (une par une ou toutes) ; une par étudiant, copiée pour un groupe puis ajustable.
  Un étudiant ne voit que sa note ; moyenne seulement si l'enseignant l'affiche et à partir de 5 notes. Un rendu noté est fermé ; l'enseignant peut le rouvrir (la note repasse en brouillon, l'étudiant est prévenu). Export CSV
  (« ; », UTF-8 avec BOM, cellules commençant par = + - @ préfixées d'une apostrophe), archive ZIP des rendus
  préparée en arrière-plan (gardée 24 h).
- **Stockage** : plafond de 2 Go par cours ; `GET /api/admin/storage` additionne tout ce qui est stocké (ressources, images,
  vidéos et miniatures des clubs, photos du réseau, avatars et bannières, pièces jointes des annonces, cours et archives
  ZIP) ; les tailles sont enregistrées à l'envoi, et celles des fichiers plus anciens sont relues dans le stockage au démarrage ;
  alerte de l'administration à 80 % de `STORAGE_QUOTA_GB` (défaut 10 Go, l'offre gratuite de R2) ou du plafond d'un cours.
- **Notifications** : catégories « Devoirs et notes » (push par défaut) et « Supports et annonces des cours » (dans
  l'appli) ; rappel 24 h avant la date limite aux seuls étudiants qui n'ont rien rendu (pendant les heures calmes, il
  part à la fin de celles-ci, 07:00 par défaut).

## Check-list de mise en production

- [ ] Secrets générés pour la prod et stockés hors du dépôt : `JWT_SIGNING_KEY`, `CODE_HASH_KEY`,
      `GROUP_SYNC_API_KEY_SHA256`, mots de passe PostgreSQL, S3 et SMTP (identifiants SMTP de dev remplacés).
- [ ] **Clés VAPID générées une seule fois** (`scripts/generate-vapid-keys.ps1`), sauvegardées avec les autres
      secrets et **jamais régénérées ni changées** : de nouvelles clés invalident tous les abonnements push.
      `Push__VapidSubject` = adresse de contact réelle.
- [ ] `Cors__AllowedOrigins__0` et `Frontend__BaseUrl` sur le domaine HTTPS de prod (le push exige HTTPS).
- [ ] Migrations appliquées depuis un script relu (`dotnet ef migrations script --idempotent`).
- [ ] `OpenApi__Enabled=false`, `Timetable__RoomOccupancy__Enabled=false` et `Branding__FsmEnabled=false` (en attente de l'accord de la faculté) ; `Classroom__Enabled` seulement pour le pilote, `STORAGE_QUOTA_GB` réglé sur l'offre R2.
- [ ] Premier admin créé (Bootstrap), puis `Bootstrap__AdminPassword` retiré de la configuration.
- [ ] Proxy : WebSocket autorisé sur `/hubs/` (voir `web/nginx.conf`), sans journaliser les query strings.
