// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'teacher_option.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TeacherOption _$TeacherOptionFromJson(Map<String, dynamic> json) =>
    TeacherOption(
      userId: json['userId'] as String,
      name: json['name'] as String,
      isPilot: json['isPilot'] as bool,
    );

Map<String, dynamic> _$TeacherOptionToJson(TeacherOption instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'isPilot': instance.isPilot,
    };
