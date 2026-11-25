// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'groups_view.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupsView _$GroupsViewFromJson(Map<String, dynamic> json) => GroupsView(
  groups: (json['groups'] as List<dynamic>)
      .map((e) => StudentGroupDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  withoutGroup: (json['withoutGroup'] as List<dynamic>)
      .map((e) => GroupPersonDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  locked: json['locked'] as bool,
  studentsCanEdit: json['studentsCanEdit'] as bool,
  myInvitations: (json['myInvitations'] as List<dynamic>)
      .map((e) => StudentGroupDto.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$GroupsViewToJson(GroupsView instance) =>
    <String, dynamic>{
      'groups': instance.groups,
      'withoutGroup': instance.withoutGroup,
      'locked': instance.locked,
      'studentsCanEdit': instance.studentsCanEdit,
      'myInvitations': instance.myInvitations,
    };
