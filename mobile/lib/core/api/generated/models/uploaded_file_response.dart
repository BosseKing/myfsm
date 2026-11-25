// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'file_kind.dart';
import 'resource_list_item.dart';

part 'uploaded_file_response.g.dart';

/// Fichier reçu (étape 1 du dépôt). ExistingResources : ressources déjà publiées avec exactement le même fichier.///
/// (empreinte SHA-256), à proposer à l'étudiant.
@JsonSerializable()
class UploadedFileResponse {
  const UploadedFileResponse({
    required this.fileId,
    required this.kind,
    required this.sizeBytes,
    required this.pageCount,
    required this.existingResources,
  });
  
  factory UploadedFileResponse.fromJson(Map<String, Object?> json) => _$UploadedFileResponseFromJson(json);
  
  final String fileId;
  final FileKind kind;
  final int sizeBytes;
  final int? pageCount;
  final List<ResourceListItem> existingResources;

  Map<String, Object?> toJson() => _$UploadedFileResponseToJson(this);
}
