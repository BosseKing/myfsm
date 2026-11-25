// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'submission_table.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SubmissionTable _$SubmissionTableFromJson(Map<String, dynamic> json) =>
    SubmissionTable(
      assignment: AssignmentDetail.fromJson(
        json['assignment'] as Map<String, dynamic>,
      ),
      rows: (json['rows'] as List<dynamic>)
          .map((e) => SubmissionRow.fromJson(e as Map<String, dynamic>))
          .toList(),
      extensions: (json['extensions'] as List<dynamic>)
          .map((e) => ExtensionDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      average: (json['average'] as num?)?.toDouble(),
      published: (json['published'] as num).toInt(),
      drafts: (json['drafts'] as num).toInt(),
    );

Map<String, dynamic> _$SubmissionTableToJson(SubmissionTable instance) =>
    <String, dynamic>{
      'assignment': instance.assignment,
      'rows': instance.rows,
      'extensions': instance.extensions,
      'average': instance.average,
      'published': instance.published,
      'drafts': instance.drafts,
    };
