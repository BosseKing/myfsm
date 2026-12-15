// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'group_import_result.g.dart';

/// Résultat d'une synchronisation. `AcademicYearChanged` : une année EduPage plus récente que.///
/// l'actuelle (`PreviousEdupageYear`) a été détectée et « nouvelle année universitaire » déclenchée.///
/// `StudentsFlaggedForReselection` : étudiants obligés de rechoisir leur classe suite à cet import.///
/// `StudentsReassigned` / `ReassignedGroups` : même année, étudiants rattachés automatiquement à.///
/// la nouvelle classe de même nom (« ancienne → nouvelle »). `GroupsWithoutReplacement` : classes.///
/// disparues sans remplaçant, dont les étudiants doivent rechoisir leur classe.///
/// `Error` : raison de l'échec, ou erreur survenue lors de la mise à jour des étudiants.
@JsonSerializable()
class GroupImportResult {
  const GroupImportResult({
    required this.runId,
    required this.succeeded,
    required this.guardTriggered,
    required this.error,
    required this.received,
    required this.activeBefore,
    required this.created,
    required this.updated,
    required this.reactivated,
    required this.deactivated,
    required this.unchanged,
    required this.unparsedNames,
    required this.finishedAt,
    this.previousEdupageYear,
    this.reassignedGroups,
    this.groupsWithoutReplacement,
    this.academicYearChanged = false,
    this.studentsFlaggedForReselection = 0,
    this.studentsReassigned = 0,
  });
  
  factory GroupImportResult.fromJson(Map<String, Object?> json) => _$GroupImportResultFromJson(json);
  
  final String runId;
  final bool succeeded;
  final bool guardTriggered;
  final String? error;
  final int received;
  final int activeBefore;
  final int created;
  final int updated;
  final int reactivated;
  final int deactivated;
  final int unchanged;
  final List<String> unparsedNames;
  final DateTime finishedAt;
  final bool academicYearChanged;
  final int? previousEdupageYear;
  final int studentsFlaggedForReselection;
  final int studentsReassigned;
  final List<String>? reassignedGroups;
  final List<String>? groupsWithoutReplacement;

  Map<String, Object?> toJson() => _$GroupImportResultToJson(this);
}
