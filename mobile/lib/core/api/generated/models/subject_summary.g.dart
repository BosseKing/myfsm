// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'subject_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SubjectSummary _$SubjectSummaryFromJson(Map<String, dynamic> json) =>
    SubjectSummary(
      key: json['key'] as String,
      name: json['name'] as String,
      resourceCount: (json['resourceCount'] as num).toInt(),
      inTimetable: json['inTimetable'] as bool,
    );

Map<String, dynamic> _$SubjectSummaryToJson(SubjectSummary instance) =>
    <String, dynamic>{
      'key': instance.key,
      'name': instance.name,
      'resourceCount': instance.resourceCount,
      'inTimetable': instance.inTimetable,
    };
