// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'club_category.dart';
import 'group_visibility.dart';

part 'community_request.g.dart';

/// Demande de club ou création de groupe. ImageId : logo envoyé avant (facultatif).
@JsonSerializable()
class CommunityRequest {
  const CommunityRequest({
    required this.name,
    required this.description,
    required this.imageId,
    required this.category,
    required this.contact,
    required this.visibility,
  });
  
  factory CommunityRequest.fromJson(Map<String, Object?> json) => _$CommunityRequestFromJson(json);
  
  final String name;
  final String description;
  final String? imageId;
  final ClubCategory? category;
  final String? contact;
  final GroupVisibility? visibility;

  Map<String, Object?> toJson() => _$CommunityRequestToJson(this);
}
