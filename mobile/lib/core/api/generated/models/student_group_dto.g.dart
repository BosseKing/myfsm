// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'student_group_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

StudentGroupDto _$StudentGroupDtoFromJson(Map<String, dynamic> json) =>
    StudentGroupDto(
      id: json['id'] as String,
      name: json['name'] as String,
      members: (json['members'] as List<dynamic>)
          .map((e) => GroupPersonDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      invited: (json['invited'] as List<dynamic>)
          .map((e) => GroupPersonDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      mine: json['mine'] as bool,
      full: json['full'] as bool,
    );

Map<String, dynamic> _$StudentGroupDtoToJson(StudentGroupDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'name': instance.name,
      'members': instance.members,
      'invited': instance.invited,
      'mine': instance.mine,
      'full': instance.full,
    };
