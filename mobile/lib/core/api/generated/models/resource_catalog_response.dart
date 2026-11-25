// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'subject_summary.dart';

part 'resource_catalog_response.g.dart';

/// Matières d'une filière et d'un niveau. CanDeposit : l'appelant peut déposer à ce niveau.
@JsonSerializable()
class ResourceCatalogResponse {
  const ResourceCatalogResponse({
    required this.program,
    required this.level,
    required this.canDeposit,
    required this.subjects,
  });
  
  factory ResourceCatalogResponse.fromJson(Map<String, Object?> json) => _$ResourceCatalogResponseFromJson(json);
  
  final String program;
  final int level;
  final bool canDeposit;
  final List<SubjectSummary> subjects;

  Map<String, Object?> toJson() => _$ResourceCatalogResponseToJson(this);
}
