// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'shared_resource.g.dart';

/// Ressource partagée sous son nom (jamais les dépôts anonymes), pour le profil public.
@JsonSerializable()
class SharedResource {
  const SharedResource({
    required this.id,
    required this.title,
    required this.type,
    required this.subjectName,
    required this.program,
    required this.level,
    required this.createdAt,
  });
  
  factory SharedResource.fromJson(Map<String, Object?> json) => _$SharedResourceFromJson(json);
  
  final String id;
  final String title;
  final String type;
  final String subjectName;
  final String program;
  final int level;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$SharedResourceToJson(this);
}
