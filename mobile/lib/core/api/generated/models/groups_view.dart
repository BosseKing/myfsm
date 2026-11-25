// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_person_dto.dart';
import 'student_group_dto.dart';

part 'groups_view.g.dart';

@JsonSerializable()
class GroupsView {
  const GroupsView({
    required this.groups,
    required this.withoutGroup,
    required this.locked,
    required this.studentsCanEdit,
    required this.myInvitations,
  });
  
  factory GroupsView.fromJson(Map<String, Object?> json) => _$GroupsViewFromJson(json);
  
  final List<StudentGroupDto> groups;
  final List<GroupPersonDto> withoutGroup;
  final bool locked;
  final bool studentsCanEdit;
  final List<StudentGroupDto> myInvitations;

  Map<String, Object?> toJson() => _$GroupsViewToJson(this);
}
