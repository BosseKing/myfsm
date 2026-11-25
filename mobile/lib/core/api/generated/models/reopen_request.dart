// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'reopen_request.g.dart';

@JsonSerializable()
class ReopenRequest {
  const ReopenRequest({
    required this.userId,
    required this.groupId,
  });
  
  factory ReopenRequest.fromJson(Map<String, Object?> json) => _$ReopenRequestFromJson(json);
  
  final String? userId;
  final String? groupId;

  Map<String, Object?> toJson() => _$ReopenRequestToJson(this);
}
