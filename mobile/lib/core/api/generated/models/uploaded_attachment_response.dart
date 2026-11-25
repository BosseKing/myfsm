// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'file_kind.dart';

part 'uploaded_attachment_response.g.dart';

@JsonSerializable()
class UploadedAttachmentResponse {
  const UploadedAttachmentResponse({
    required this.fileId,
    required this.name,
    required this.kind,
    required this.sizeBytes,
    required this.pageCount,
  });
  
  factory UploadedAttachmentResponse.fromJson(Map<String, Object?> json) => _$UploadedAttachmentResponseFromJson(json);
  
  final String fileId;
  final String name;
  final FileKind kind;
  final int sizeBytes;
  final int? pageCount;

  Map<String, Object?> toJson() => _$UploadedAttachmentResponseToJson(this);
}
