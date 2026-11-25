// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'delivery_mode.dart';

part 'settings_request.g.dart';

@JsonSerializable()
class SettingsRequest {
  const SettingsRequest({
    required this.modes,
    required this.quietEnabled,
    required this.quietStart,
    required this.quietEnd,
  });
  
  factory SettingsRequest.fromJson(Map<String, Object?> json) => _$SettingsRequestFromJson(json);
  
  final Map<String, DeliveryMode> modes;
  final bool quietEnabled;
  final String quietStart;
  final String quietEnd;

  Map<String, Object?> toJson() => _$SettingsRequestToJson(this);
}
