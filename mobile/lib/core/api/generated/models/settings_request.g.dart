// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'settings_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SettingsRequest _$SettingsRequestFromJson(Map<String, dynamic> json) =>
    SettingsRequest(
      modes: (json['modes'] as Map<String, dynamic>).map(
        (k, e) => MapEntry(k, DeliveryMode.fromJson(e)),
      ),
      quietEnabled: json['quietEnabled'] as bool,
      quietStart: json['quietStart'] as String,
      quietEnd: json['quietEnd'] as String,
    );

Map<String, dynamic> _$SettingsRequestToJson(SettingsRequest instance) =>
    <String, dynamic>{
      'modes': instance.modes,
      'quietEnabled': instance.quietEnabled,
      'quietStart': instance.quietStart,
      'quietEnd': instance.quietEnd,
    };
