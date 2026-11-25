// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'exam_session.dart';
import 'resource_type.dart';

part 'create_resource_request.g.dart';

/// AcceptRules : case « J'ai lu les règles » (pas de livres ni de documents protégés, pas de sujets à venir).
@JsonSerializable()
class CreateResourceRequest {
  const CreateResourceRequest({
    required this.fileId,
    required this.program,
    required this.level,
    required this.subjectKey,
    required this.type,
    required this.examYear,
    required this.examSession,
    required this.title,
    required this.description,
    required this.anonymous,
    required this.acceptRules,
  });
  
  factory CreateResourceRequest.fromJson(Map<String, Object?> json) => _$CreateResourceRequestFromJson(json);
  
  final String fileId;
  final String program;
  final int level;
  final String subjectKey;
  final ResourceType type;
  final int? examYear;
  final ExamSession? examSession;
  final String title;
  final String? description;
  final bool anonymous;
  final bool acceptRules;

  Map<String, Object?> toJson() => _$CreateResourceRequestToJson(this);
}
