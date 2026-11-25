// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'connections_visibility.dart';
import 'request_policy.dart';

part 'privacy_request.g.dart';

@JsonSerializable()
class PrivacyRequest {
  const PrivacyRequest({
    required this.requestPolicy,
    required this.connectionsVisibility,
  });
  
  factory PrivacyRequest.fromJson(Map<String, Object?> json) => _$PrivacyRequestFromJson(json);
  
  final RequestPolicy requestPolicy;
  final ConnectionsVisibility connectionsVisibility;

  Map<String, Object?> toJson() => _$PrivacyRequestToJson(this);
}
