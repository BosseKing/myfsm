// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'person_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PersonDto _$PersonDtoFromJson(Map<String, dynamic> json) => PersonDto(
  userId: json['userId'] as String,
  name: json['name'] as String,
  accountRole: json['accountRole'] as String,
  classLabel: json['classLabel'] as String?,
  role: CommunityRole.fromJson(json['role']),
  membership: Membership.fromJson(json['membership']),
  position: json['position'] as String?,
  since: json['since'] == null ? null : DateTime.parse(json['since'] as String),
  isMe: json['isMe'] as bool,
  handle: json['handle'] as String?,
  avatarUrl: json['avatarUrl'] as String?,
);

Map<String, dynamic> _$PersonDtoToJson(PersonDto instance) => <String, dynamic>{
  'userId': instance.userId,
  'name': instance.name,
  'accountRole': instance.accountRole,
  'classLabel': instance.classLabel,
  'role': instance.role,
  'membership': instance.membership,
  'position': instance.position,
  'since': instance.since?.toIso8601String(),
  'isMe': instance.isMe,
  'handle': instance.handle,
  'avatarUrl': instance.avatarUrl,
};
