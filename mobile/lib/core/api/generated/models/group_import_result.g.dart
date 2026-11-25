// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_import_result.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupImportResult _$GroupImportResultFromJson(Map<String, dynamic> json) =>
    GroupImportResult(
      runId: json['runId'] as String,
      succeeded: json['succeeded'] as bool,
      guardTriggered: json['guardTriggered'] as bool,
      error: json['error'] as String?,
      received: (json['received'] as num).toInt(),
      activeBefore: (json['activeBefore'] as num).toInt(),
      created: (json['created'] as num).toInt(),
      updated: (json['updated'] as num).toInt(),
      reactivated: (json['reactivated'] as num).toInt(),
      deactivated: (json['deactivated'] as num).toInt(),
      unchanged: (json['unchanged'] as num).toInt(),
      unparsedNames: (json['unparsedNames'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      finishedAt: DateTime.parse(json['finishedAt'] as String),
      previousEdupageYear: (json['previousEdupageYear'] as num?)?.toInt(),
      reassignedGroups: (json['reassignedGroups'] as List<dynamic>?)
          ?.map((e) => e as String)
          .toList(),
      groupsWithoutReplacement:
          (json['groupsWithoutReplacement'] as List<dynamic>?)
              ?.map((e) => e as String)
              .toList(),
      academicYearChanged: json['academicYearChanged'] as bool? ?? false,
      studentsFlaggedForReselection:
          (json['studentsFlaggedForReselection'] as num?)?.toInt() ?? 0,
      studentsReassigned: (json['studentsReassigned'] as num?)?.toInt() ?? 0,
    );

Map<String, dynamic> _$GroupImportResultToJson(GroupImportResult instance) =>
    <String, dynamic>{
      'runId': instance.runId,
      'succeeded': instance.succeeded,
      'guardTriggered': instance.guardTriggered,
      'error': instance.error,
      'received': instance.received,
      'activeBefore': instance.activeBefore,
      'created': instance.created,
      'updated': instance.updated,
      'reactivated': instance.reactivated,
      'deactivated': instance.deactivated,
      'unchanged': instance.unchanged,
      'unparsedNames': instance.unparsedNames,
      'finishedAt': instance.finishedAt.toIso8601String(),
      'academicYearChanged': instance.academicYearChanged,
      'previousEdupageYear': instance.previousEdupageYear,
      'studentsFlaggedForReselection': instance.studentsFlaggedForReselection,
      'studentsReassigned': instance.studentsReassigned,
      'reassignedGroups': instance.reassignedGroups,
      'groupsWithoutReplacement': instance.groupsWithoutReplacement,
    };
