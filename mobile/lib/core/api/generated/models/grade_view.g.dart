// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'grade_view.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GradeView _$GradeViewFromJson(Map<String, dynamic> json) => GradeView(
  points: (json['points'] as num?)?.toDouble(),
  maxPoints: (json['maxPoints'] as num).toDouble(),
  comment: json['comment'] as String?,
  publishedAt: json['publishedAt'] == null
      ? null
      : DateTime.parse(json['publishedAt'] as String),
  average: (json['average'] as num?)?.toDouble(),
);

Map<String, dynamic> _$GradeViewToJson(GradeView instance) => <String, dynamic>{
  'points': instance.points,
  'maxPoints': instance.maxPoints,
  'comment': instance.comment,
  'publishedAt': instance.publishedAt?.toIso8601String(),
  'average': instance.average,
};
