// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'connections_visibility.dart';
import 'request_policy.dart';

part 'profile_privacy.g.dart';

/// Réglages de confidentialité (visibles seulement par le titulaire du profil).
@JsonSerializable()
class ProfilePrivacy {
  const ProfilePrivacy({
    required this.requestPolicy,
    required this.connectionsVisibility,
  });
  
  factory ProfilePrivacy.fromJson(Map<String, Object?> json) => _$ProfilePrivacyFromJson(json);
  
  final RequestPolicy requestPolicy;
  final ConnectionsVisibility connectionsVisibility;

  Map<String, Object?> toJson() => _$ProfilePrivacyToJson(this);
}
