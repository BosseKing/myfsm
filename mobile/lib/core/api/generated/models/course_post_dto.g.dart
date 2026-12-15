// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_post_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CoursePostDto _$CoursePostDtoFromJson(Map<String, dynamic> json) =>
    CoursePostDto(
      id: json['id'] as String,
      author: PersonRef.fromJson(json['author'] as Map<String, dynamic>),
      body: json['body'] as String,
      createdAt: DateTime.parse(json['createdAt'] as String),
      editedAt: json['editedAt'] == null
          ? null
          : DateTime.parse(json['editedAt'] as String),
      canEdit: json['canEdit'] as bool,
      canComment: json['canComment'] as bool,
    );

Map<String, dynamic> _$CoursePostDtoToJson(CoursePostDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'author': instance.author,
      'body': instance.body,
      'createdAt': instance.createdAt.toIso8601String(),
      'editedAt': instance.editedAt?.toIso8601String(),
      'canEdit': instance.canEdit,
      'canComment': instance.canComment,
    };
