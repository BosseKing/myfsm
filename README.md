# myFSM

Le réseau des étudiants de la Faculté des Sciences de Monastir, sur le web et sur mobile : emploi du temps, salles libres, annonces, cours et entraide au même endroit.

Projet personnel, conçu et développé seul. Il n'est pas déployé pour la faculté.

![myFSM](docs/screenshots/02-accueil-connecte.png)

## Le problème

À la FSM, l'information utile à un étudiant est éparpillée. L'emploi du temps est sur EduPage, peu lisible sur téléphone. Les annonces circulent dans des groupes Facebook et WhatsApp. Trouver une salle libre pour réviser se fait en passant de porte en porte. Les supports de cours se perdent d'une promotion à l'autre.

## La solution

Une application web (PWA) et une application mobile Flutter, réservées aux étudiants vérifiés de la faculté :

- l'emploi du temps de sa classe, synchronisé chaque nuit depuis EduPage ;
- les salles libres, maintenant ou sur un créneau choisi ;
- les annonces ciblées par classe ou filière, publiées par les délégués et l'administration ;
- les cours, devoirs et ressources partagés par matière ;
- un réseau entre étudiants, avec clubs et groupes.

## Aperçu

| | |
|---|---|
| ![Emploi du temps](docs/screenshots/03-emploi-du-temps.png) | ![Salles libres](docs/screenshots/04-salles.png) |
| Emploi du temps de la semaine | Salles libres sur un créneau |

<p align="center">
  <img src="docs/screenshots/09-mobile-accueil.png" alt="myFSM sur téléphone" width="280">
</p>

## Technologies

- **Backend** : ASP.NET Core (.NET 10), monolithe modulaire, PostgreSQL, Redis
- **Web** : React, TypeScript, Vite, PWA
- **Mobile** : Flutter
- **Outils** : Docker, tests xUnit et Testcontainers

Installation et détails techniques : [docs/DEVELOPPEMENT.md](docs/DEVELOPPEMENT.md)

## Auteur

Hamissou Nomao Anas · [LinkedIn](https://www.linkedin.com/in/hamissou-anas) · [GitHub](https://github.com/BosseKing)
