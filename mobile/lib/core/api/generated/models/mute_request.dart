// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'mute_request.g.dart';

@JsonSerializable()
class MuteRequest {
  const MuteRequest({
    required this.label,
  });
  
  factory MuteRequest.fromJson(Map<String, Object?> json) => _$MuteRequestFromJson(json);
  
  final String label;

  Map<String, Object?> toJson() => _$MuteRequestToJson(this);
}
