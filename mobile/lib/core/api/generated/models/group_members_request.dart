// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'group_members_request.g.dart';

@JsonSerializable()
class GroupMembersRequest {
  const GroupMembersRequest({
    required this.userIds,
  });
  
  factory GroupMembersRequest.fromJson(Map<String, Object?> json) => _$GroupMembersRequestFromJson(json);
  
  final List<String> userIds;

  Map<String, Object?> toJson() => _$GroupMembersRequestToJson(this);
}
