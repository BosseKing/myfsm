# Fixtures EduPage (fsm.edupage.org)

Réponses brutes capturées le 16/11/2026 sur les endpoints JSON publics utilisés par la page
https://fsm.edupage.org/timetable/ :

| Fichier | Requête |
|---|---|
| `ttviewer_getTTViewerData.json` | `POST /timetable/server/ttviewer.js?__func=getTTViewerData` — corps `{"__args":[null,2025],"__gsh":"00000000"}` — liste des emplois du temps publiés (réponse complète) |
| `regulartt_20_reduced.json` | `POST /timetable/server/regulartt.js?__func=regularttGetData` — corps `{"__args":[null,"20"],"__gsh":"00000000"}` — emploi du temps n° 20 « Semestre I 2026-2027 » |

`regulartt_20_reduced.json` est la réponse brute **réduite aux tables** `globals`, `periods`, `days`,
`daysdefs`, `weeksdefs`, `termsdefs`, `weeks`, `terms`, `classes`, `classrooms`, `cards`, `lessons`, `subjects`,
`teachers` et `groups` (structure JSON inchangée). Pour ne garder aucune donnée personnelle :

- `cards` (créneaux placés) : complète, champs `id`, `lessonid`, `period`, `days`, `weeks`, `classroomids` ;
- `lessons` (cours) : champs `id`, `classids`, `count`, `durationperiods`, `subjectid`, `teacherids`, `groupids`
  — `studentids` (identifiants d'élèves) retiré ;
- `subjects` (`id`, `name`, `short`) et `groups` (`id`, `name`, `classid`, `entireclass`) : données de
  l'établissement, sans nom de personne ;
- `teachers` : **pseudonymisés** — seul `id` est conservé, `short` est remplacé par « Enseignant N » ;
- `divisions`, `students`… retirées.
