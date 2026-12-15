// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'app_config.g.dart';

/// Réglages publics de l'interface.
@JsonSerializable()
class AppConfig {
  const AppConfig({
    required this.fsmBranding,
  });
  
  factory AppConfig.fromJson(Map<String, Object?> json) => _$AppConfigFromJson(json);
  
  /// Logo de la Faculté des Sciences de Monastir affiché (accord de la faculté obtenu).
  final bool fsmBranding;

  Map<String, Object?> toJson() => _$AppConfigToJson(this);
}
