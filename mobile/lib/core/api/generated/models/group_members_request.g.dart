// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_members_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupMembersRequest _$GroupMembersRequestFromJson(Map<String, dynamic> json) =>
    GroupMembersRequest(
      userIds: (json['userIds'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$GroupMembersRequestToJson(
  GroupMembersRequest instance,
) => <String, dynamic>{'userIds': instance.userIds};
