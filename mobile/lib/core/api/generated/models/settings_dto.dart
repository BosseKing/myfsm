// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'category_setting.dart';

part 'settings_dto.g.dart';

/// Réglages : modes par catégorie et heures calmes (heure de Tunis, 22:00 → 07:00 par défaut).
@JsonSerializable()
class SettingsDto {
  const SettingsDto({
    required this.categories,
    required this.quietEnabled,
    required this.quietStart,
    required this.quietEnd,
    required this.pushAvailable,
  });
  
  factory SettingsDto.fromJson(Map<String, Object?> json) => _$SettingsDtoFromJson(json);
  
  final List<CategorySetting> categories;
  final bool quietEnabled;
  final String quietStart;
  final String quietEnd;
  final bool pushAvailable;

  Map<String, Object?> toJson() => _$SettingsDtoToJson(this);
}
