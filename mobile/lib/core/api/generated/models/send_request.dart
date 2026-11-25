// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'send_request.g.dart';

/// Message : petit mot facultatif (200 caractères).
@JsonSerializable()
class SendRequest {
  const SendRequest({
    required this.userId,
    required this.message,
  });
  
  factory SendRequest.fromJson(Map<String, Object?> json) => _$SendRequestFromJson(json);
  
  final String userId;
  final String? message;

  Map<String, Object?> toJson() => _$SendRequestToJson(this);
}
