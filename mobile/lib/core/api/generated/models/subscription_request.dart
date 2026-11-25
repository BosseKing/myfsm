// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'subscription_request.g.dart';

/// Abonnement envoyé par le navigateur (PushSubscription.toJSON()).
@JsonSerializable()
class SubscriptionRequest {
  const SubscriptionRequest({
    required this.endpoint,
    required this.p256dh,
    required this.auth,
    required this.label,
  });
  
  factory SubscriptionRequest.fromJson(Map<String, Object?> json) => _$SubscriptionRequestFromJson(json);
  
  final String endpoint;
  final String p256dh;
  final String auth;
  final String? label;

  Map<String, Object?> toJson() => _$SubscriptionRequestToJson(this);
}
