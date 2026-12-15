// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'posting_suspension_dto.g.dart';

@JsonSerializable()
class PostingSuspensionDto {
  const PostingSuspensionDto({
    required this.userId,
    required this.name,
    required this.until,
    required this.reason,
  });
  
  factory PostingSuspensionDto.fromJson(Map<String, Object?> json) => _$PostingSuspensionDtoFromJson(json);
  
  final String userId;
  final String name;
  final DateTime until;
  final String? reason;

  Map<String, Object?> toJson() => _$PostingSuspensionDtoToJson(this);
}
