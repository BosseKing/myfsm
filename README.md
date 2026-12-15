# myFSM

Réseau et espace de travail des étudiants de la Faculté des Sciences de Monastir.

![Page d'accueil de myFSM](docs/screenshots/01-accueil.png)

## Fonctionnalités

- Emploi du temps synchronisé depuis EduPage (semaines A et B) et recherche de salles libres par créneau.
- Annonces ciblées par classe, niveau, filière ou faculté, avec signalement et modération.
- Cours et devoirs : supports, rendus, notes (module Classroom, activable).
- Ressources partagées par matière (cours, résumés, TD, TP, examens), rangées comme une bibliothèque.
- Clubs et groupes : publications, événements, membres.
- Réseau : profils, connexions, publications, recherche.
- Notifications dans l'application, en temps réel et en push (PWA).
- Comptes étudiants vérifiés par l'adresse universitaire ; rôles Étudiant, Délégué, Enseignant et Admin.
- Blocage des robots d'aspiration et des robots d'IA, journal des visites pour l'administration.
- Application mobile Flutter (Android, iOS) dans [`mobile/`](mobile/README.md).

## Aperçu

| | |
|---|---|
| ![Accueil connecté](docs/screenshots/02-accueil-connecte.png) | ![Emploi du temps](docs/screenshots/03-emploi-du-temps.png) |
| Accueil connecté : fil, prochain cours, suggestions. | Emploi du temps de la semaine. |
| ![Salles libres](docs/screenshots/04-salles.png) | ![Cours et devoirs](docs/screenshots/05-cours.png) |
| Salles libres sur un créneau. | Un cours et ses devoirs. |
| ![Annonce](docs/screenshots/06-annonce.png) | ![Club](docs/screenshots/07-clubs.png) |
| Une annonce de l'administration. | La page d'un club. |
| ![Profil](docs/screenshots/08-reseau.png) | ![Accueil sur téléphone](docs/screenshots/09-mobile-accueil.png) |
| Le profil d'un membre. | L'accueil sur téléphone. |
| ![Emploi du temps sur téléphone](docs/screenshots/10-mobile-emploi.png) | |
| L'emploi du temps sur téléphone, jour par jour. | |

## Architecture

Monolithe modulaire ASP.NET Core (.NET 10) : douze modules, un schéma PostgreSQL et un historique de migrations par
module. Redis sert au cache, aux limites de débit et à la révocation des sessions. Le frontend React + TypeScript est
une PWA qui appelle l'API avec un client généré depuis l'OpenAPI. Les frontières entre couches et entre modules sont
vérifiées par des tests d'architecture.

| Partie | Technologies |
|---|---|
| API | ASP.NET Core .NET 10, Minimal APIs, SignalR, FluentValidation |
| Données | PostgreSQL 17, EF Core 10 (Npgsql), Redis 7, stockage compatible S3 |
| Web | React 19, TypeScript, Vite, TanStack Query, PWA, client OpenAPI (openapi-typescript, openapi-fetch) |
| Mobile | Flutter |
| Exécution | Docker Compose, nginx |
| Tests | xUnit v3, Testcontainers, NetArchTest |

## Lancer le projet

```bash
cp .env.example .env
docker compose up -d --build
```

Puis ouvrir http://localhost:3000. Les salles libres et les cours sont désactivés par défaut
(`ROOM_OCCUPANCY_ENABLED` et `CLASSROOM_ENABLED` dans `.env`). Comptes et données de test, configuration,
lancement sans Docker : [docs/DEVELOPPEMENT.md](docs/DEVELOPPEMENT.md).

## Tests

Tests unitaires, d'intégration (PostgreSQL et Redis réels avec Testcontainers, Docker requis) et d'architecture :

```bash
dotnet test --solution FsmHub.slnx
```

## Auteur

Hamissou Nomao Anas · [github.com/BosseKing](https://github.com/BosseKing) ·
[linkedin.com/in/hamissou-anas](https://www.linkedin.com/in/hamissou-anas)
