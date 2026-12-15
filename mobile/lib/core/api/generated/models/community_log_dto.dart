// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'community_action.dart';

part 'community_log_dto.g.dart';

@JsonSerializable()
class CommunityLogDto {
  const CommunityLogDto({
    required this.action,
    required this.actorName,
    required this.note,
    required this.createdAt,
  });
  
  factory CommunityLogDto.fromJson(Map<String, Object?> json) => _$CommunityLogDtoFromJson(json);
  
  final CommunityAction action;
  final String actorName;
  final String? note;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$CommunityLogDtoToJson(this);
}
