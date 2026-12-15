// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'delivery_mode.dart';
import 'notification_category.dart';

part 'category_setting.g.dart';

/// Mode d'une catégorie ; CanDisable : faux pour Compte et Modération.
@JsonSerializable()
class CategorySetting {
  const CategorySetting({
    required this.category,
    required this.mode,
    required this.canDisable,
  });
  
  factory CategorySetting.fromJson(Map<String, Object?> json) => _$CategorySettingFromJson(json);
  
  final NotificationCategory category;
  final DeliveryMode mode;
  final bool canDisable;

  Map<String, Object?> toJson() => _$CategorySettingToJson(this);
}
