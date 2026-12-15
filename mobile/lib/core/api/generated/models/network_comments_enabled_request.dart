// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'network_comments_enabled_request.g.dart';

@JsonSerializable()
class NetworkCommentsEnabledRequest {
  const NetworkCommentsEnabledRequest({
    required this.enabled,
  });
  
  factory NetworkCommentsEnabledRequest.fromJson(Map<String, Object?> json) => _$NetworkCommentsEnabledRequestFromJson(json);
  
  final bool enabled;

  Map<String, Object?> toJson() => _$NetworkCommentsEnabledRequestToJson(this);
}
