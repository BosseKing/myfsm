// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'category_setting.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CategorySetting _$CategorySettingFromJson(Map<String, dynamic> json) =>
    CategorySetting(
      category: NotificationCategory.fromJson(json['category']),
      mode: DeliveryMode.fromJson(json['mode']),
      canDisable: json['canDisable'] as bool,
    );

Map<String, dynamic> _$CategorySettingToJson(CategorySetting instance) =>
    <String, dynamic>{
      'category': instance.category,
      'mode': instance.mode,
      'canDisable': instance.canDisable,
    };
