// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'grade_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GradeRequest _$GradeRequestFromJson(Map<String, dynamic> json) => GradeRequest(
  points: (json['points'] as num?)?.toDouble(),
  comment: json['comment'] as String?,
);

Map<String, dynamic> _$GradeRequestToJson(GradeRequest instance) =>
    <String, dynamic>{'points': instance.points, 'comment': instance.comment};
