// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'target_dto.dart';

part 'publish_options.g.dart';

/// Ce que l'appelant peut publier. AnyTarget : enseignant ou admin (arbre complet des classes).///
/// Suggested : cibles proposées (pour un délégué : sa classe, son TD, sa section, son niveau).
@JsonSerializable()
class PublishOptions {
  const PublishOptions({
    required this.canPublish,
    required this.anyTarget,
    required this.canTargetFac,
    required this.suggested,
    required this.activePins,
    required this.maxActivePins,
  });
  
  factory PublishOptions.fromJson(Map<String, Object?> json) => _$PublishOptionsFromJson(json);
  
  final bool canPublish;
  final bool anyTarget;
  final bool canTargetFac;
  final List<TargetDto> suggested;
  final int activePins;
  final int? maxActivePins;

  Map<String, Object?> toJson() => _$PublishOptionsToJson(this);
}
