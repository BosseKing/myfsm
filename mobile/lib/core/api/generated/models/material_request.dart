// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'material_kind.dart';

part 'material_request.g.dart';

@JsonSerializable()
class MaterialRequest {
  const MaterialRequest({
    required this.chapterId,
    required this.kind,
    required this.title,
    required this.body,
    required this.url,
    required this.fileId,
  });
  
  factory MaterialRequest.fromJson(Map<String, Object?> json) => _$MaterialRequestFromJson(json);
  
  final String chapterId;
  final MaterialKind kind;
  final String title;
  final String? body;
  final String? url;
  final String? fileId;

  Map<String, Object?> toJson() => _$MaterialRequestToJson(this);
}
