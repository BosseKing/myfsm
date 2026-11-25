// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'timetable_group_dto.g.dart';

@JsonSerializable()
class TimetableGroupDto {
  const TimetableGroupDto({
    required this.id,
    required this.fullName,
  });
  
  factory TimetableGroupDto.fromJson(Map<String, Object?> json) => _$TimetableGroupDtoFromJson(json);
  
  final String id;
  final String fullName;

  Map<String, Object?> toJson() => _$TimetableGroupDtoToJson(this);
}
