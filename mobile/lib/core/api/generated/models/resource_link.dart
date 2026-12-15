// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'resource_link.g.dart';

/// Ressource jointe à une annonce ou à une publication : un lien vers la ressource, jamais une copie du fichier.
@JsonSerializable()
class ResourceLink {
  const ResourceLink({
    required this.id,
    required this.title,
    required this.type,
    required this.subjectName,
    required this.program,
    required this.level,
  });
  
  factory ResourceLink.fromJson(Map<String, Object?> json) => _$ResourceLinkFromJson(json);
  
  final String id;
  final String title;
  final String type;
  final String subjectName;
  final String program;
  final int level;

  Map<String, Object?> toJson() => _$ResourceLinkToJson(this);
}
