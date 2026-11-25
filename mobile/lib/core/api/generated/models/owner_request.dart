// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'owner_request.g.dart';

/// Réattribution du rôle de responsable par l'administration (motif obligatoire).
@JsonSerializable()
class OwnerRequest {
  const OwnerRequest({
    required this.userId,
    required this.reason,
  });
  
  factory OwnerRequest.fromJson(Map<String, Object?> json) => _$OwnerRequestFromJson(json);
  
  final String userId;
  final String? reason;

  Map<String, Object?> toJson() => _$OwnerRequestToJson(this);
}
