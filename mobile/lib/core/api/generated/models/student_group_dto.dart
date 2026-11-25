// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_person_dto.dart';

part 'student_group_dto.g.dart';

@JsonSerializable()
class StudentGroupDto {
  const StudentGroupDto({
    required this.id,
    required this.name,
    required this.members,
    required this.invited,
    required this.mine,
    required this.full,
  });
  
  factory StudentGroupDto.fromJson(Map<String, Object?> json) => _$StudentGroupDtoFromJson(json);
  
  final String id;
  final String name;
  final List<GroupPersonDto> members;
  final List<GroupPersonDto> invited;
  final bool mine;
  final bool full;

  Map<String, Object?> toJson() => _$StudentGroupDtoToJson(this);
}
