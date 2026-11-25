// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'exam_session.dart';
import 'file_kind.dart';
import 'resource_status.dart';
import 'resource_type.dart';

part 'resource_list_item.g.dart';

/// Uploader : « Yasmine B. », nom complet d'un enseignant, ou « Anonyme » (les modérateurs voient le vrai nom).///
/// Status n'est utile qu'à l'auteur et aux modérateurs (les autres ne voient que les ressources visibles).
@JsonSerializable()
class ResourceListItem {
  const ResourceListItem({
    required this.id,
    required this.title,
    required this.type,
    required this.subjectKey,
    required this.subjectName,
    required this.program,
    required this.level,
    required this.examYear,
    required this.examSession,
    required this.uploader,
    required this.uploaderIsTeacher,
    required this.createdAt,
    required this.downloadCount,
    required this.fileKind,
    required this.fileSize,
    required this.pageCount,
    required this.previewable,
    required this.status,
  });
  
  factory ResourceListItem.fromJson(Map<String, Object?> json) => _$ResourceListItemFromJson(json);
  
  final String id;
  final String title;
  final ResourceType type;
  final String subjectKey;
  final String subjectName;
  final String program;
  final int level;
  final int? examYear;
  final ExamSession? examSession;
  final String uploader;
  final bool uploaderIsTeacher;
  final DateTime createdAt;
  final int downloadCount;
  final FileKind fileKind;
  final int fileSize;
  final int? pageCount;
  final bool previewable;
  final ResourceStatus status;

  Map<String, Object?> toJson() => _$ResourceListItemToJson(this);
}
