// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'posting_suspension_request.g.dart';

/// Until : fin de la suspension (dans le futur) ; Reason : motif (obligatoire, montré au compte).
@JsonSerializable()
class PostingSuspensionRequest {
  const PostingSuspensionRequest({
    required this.until,
    required this.reason,
  });
  
  factory PostingSuspensionRequest.fromJson(Map<String, Object?> json) => _$PostingSuspensionRequestFromJson(json);
  
  final DateTime until;
  final String reason;

  Map<String, Object?> toJson() => _$PostingSuspensionRequestToJson(this);
}
