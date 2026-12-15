// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'exam_session.dart';
import 'resource_type.dart';

part 'update_resource_request.g.dart';

@JsonSerializable()
class UpdateResourceRequest {
  const UpdateResourceRequest({
    required this.subjectKey,
    required this.type,
    required this.examYear,
    required this.examSession,
    required this.title,
    required this.description,
    required this.anonymous,
  });
  
  factory UpdateResourceRequest.fromJson(Map<String, Object?> json) => _$UpdateResourceRequestFromJson(json);
  
  final String subjectKey;
  final ResourceType type;
  final int? examYear;
  final ExamSession? examSession;
  final String title;
  final String? description;
  final bool anonymous;

  Map<String, Object?> toJson() => _$UpdateResourceRequestToJson(this);
}
