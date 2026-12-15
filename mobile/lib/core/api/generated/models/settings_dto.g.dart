// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'settings_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SettingsDto _$SettingsDtoFromJson(Map<String, dynamic> json) => SettingsDto(
  categories: (json['categories'] as List<dynamic>)
      .map((e) => CategorySetting.fromJson(e as Map<String, dynamic>))
      .toList(),
  quietEnabled: json['quietEnabled'] as bool,
  quietStart: json['quietStart'] as String,
  quietEnd: json['quietEnd'] as String,
  pushAvailable: json['pushAvailable'] as bool,
);

Map<String, dynamic> _$SettingsDtoToJson(SettingsDto instance) =>
    <String, dynamic>{
      'categories': instance.categories,
      'quietEnabled': instance.quietEnabled,
      'quietStart': instance.quietStart,
      'quietEnd': instance.quietEnd,
      'pushAvailable': instance.pushAvailable,
    };
