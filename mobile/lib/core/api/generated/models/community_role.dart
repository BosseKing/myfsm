// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Rôle de gestion. Responsable : responsable du club ou créateur du groupe (un seul, transférable).///
/// Rédacteur : clubs seulement (publie).
@JsonEnum()
enum CommunityRole {
  @JsonValue('Aucun')
  aucun('Aucun'),
  @JsonValue('Redacteur')
  redacteur('Redacteur'),
  @JsonValue('Admin')
  admin('Admin'),
  @JsonValue('Responsable')
  responsable('Responsable'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const CommunityRole(this.json);

  factory CommunityRole.fromJson(dynamic json) => values.firstWhere(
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
  static List<CommunityRole> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
