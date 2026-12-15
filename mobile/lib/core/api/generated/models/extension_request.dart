// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'extension_request.g.dart';

@JsonSerializable()
class ExtensionRequest {
  const ExtensionRequest({
    required this.userId,
    required this.groupId,
    required this.due,
  });
  
  factory ExtensionRequest.fromJson(Map<String, Object?> json) => _$ExtensionRequestFromJson(json);
  
  final String? userId;
  final String? groupId;
  final String due;

  Map<String, Object?> toJson() => _$ExtensionRequestToJson(this);
}
