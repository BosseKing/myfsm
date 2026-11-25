// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'grade_row_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GradeRowDto _$GradeRowDtoFromJson(Map<String, dynamic> json) => GradeRowDto(
  userId: json['userId'] as String,
  name: json['name'] as String,
  points: (json['points'] as num?)?.toDouble(),
  comment: json['comment'] as String?,
  status: json['status'] == null ? null : GradeStatus.fromJson(json['status']),
  leftCourse: json['leftCourse'] as bool,
);

Map<String, dynamic> _$GradeRowDtoToJson(GradeRowDto instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'points': instance.points,
      'comment': instance.comment,
      'status': instance.status,
      'leftCourse': instance.leftCourse,
    };
