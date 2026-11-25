// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'profile_request.g.dart';

/// Bio (300 caractères), compétences (15 au plus), liens https (LinkedIn et GitHub sur leur domaine).
@JsonSerializable()
class ProfileRequest {
  const ProfileRequest({
    required this.bio,
    required this.tags,
    required this.linkedIn,
    required this.gitHub,
    required this.website,
  });
  
  factory ProfileRequest.fromJson(Map<String, Object?> json) => _$ProfileRequestFromJson(json);
  
  final String? bio;
  final List<String>? tags;
  final String? linkedIn;
  final String? gitHub;
  final String? website;

  Map<String, Object?> toJson() => _$ProfileRequestToJson(this);
}
