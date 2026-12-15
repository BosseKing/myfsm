// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'posting_ban_dto.g.dart';

/// Publication suspendue par l'administration (visible par le titulaire du profil et l'administration).
@JsonSerializable()
class PostingBanDto {
  const PostingBanDto({
    required this.until,
    required this.reason,
  });
  
  factory PostingBanDto.fromJson(Map<String, Object?> json) => _$PostingBanDtoFromJson(json);
  
  final DateTime until;
  final String? reason;

  Map<String, Object?> toJson() => _$PostingBanDtoToJson(this);
}
