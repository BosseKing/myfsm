// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Contenus signalables du réseau (type du contenu pour le moteur d'interactions ; l'identifiant d'un profil, d'une photo ou d'une bannière est celui du compte).
@JsonEnum()
enum NetworkReportTarget {
  @JsonValue('Profil')
  profil('Profil'),
  @JsonValue('Photo')
  photo('Photo'),
  @JsonValue('Banniere')
  banniere('Banniere'),
  @JsonValue('Publication')
  publication('Publication'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const NetworkReportTarget(this.json);

  factory NetworkReportTarget.fromJson(dynamic json) => values.firstWhere(
        (e) => e.json == json,
        orElse: () => $unknown,
      );

  final dynamic json;
  dynamic toJson() {
    final value = json;
    if (value == null) {
      throw StateError('Cannot convert enum value with null JSON representation to dynamic. '
          'This usually happens for \$unknown or @JsonValue(null) entries.');
    }
    return value as dynamic;
  }

  @override
  String toString() => json?.toString() ?? super.toString();
  /// Returns all defined enum values excluding the $unknown value.
  static List<NetworkReportTarget> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
