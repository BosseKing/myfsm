// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'create_group_request.g.dart';

@JsonSerializable()
class CreateGroupRequest {
  const CreateGroupRequest({
    required this.name,
    required this.memberIds,
  });
  
  factory CreateGroupRequest.fromJson(Map<String, Object?> json) => _$CreateGroupRequestFromJson(json);
  
  final String? name;
  final List<String>? memberIds;

  Map<String, Object?> toJson() => _$CreateGroupRequestToJson(this);
}
