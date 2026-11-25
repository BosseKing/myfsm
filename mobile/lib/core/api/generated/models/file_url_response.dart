// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'file_url_response.g.dart';

/// URL signée de courte durée (aperçu ou téléchargement).
@JsonSerializable()
class FileUrlResponse {
  const FileUrlResponse({
    required this.url,
    required this.fileName,
    required this.contentType,
    required this.expiresAt,
  });
  
  factory FileUrlResponse.fromJson(Map<String, Object?> json) => _$FileUrlResponseFromJson(json);
  
  final String url;
  final String fileName;
  final String contentType;
  final DateTime expiresAt;

  Map<String, Object?> toJson() => _$FileUrlResponseToJson(this);
}
