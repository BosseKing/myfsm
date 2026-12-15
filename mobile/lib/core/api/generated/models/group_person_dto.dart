// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'group_person_dto.g.dart';

@JsonSerializable()
class GroupPersonDto {
  const GroupPersonDto({
    required this.userId,
    required this.name,
  });
  
  factory GroupPersonDto.fromJson(Map<String, Object?> json) => _$GroupPersonDtoFromJson(json);
  
  final String userId;
  final String name;

  Map<String, Object?> toJson() => _$GroupPersonDtoToJson(this);
}
