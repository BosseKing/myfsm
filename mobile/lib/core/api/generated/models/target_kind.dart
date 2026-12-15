// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Portée d'une cible, de la plus large à la plus précise.
@JsonEnum()
enum TargetKind {
  @JsonValue('Fac')
  fac('Fac'),
  @JsonValue('Filiere')
  filiere('Filiere'),
  @JsonValue('Niveau')
  niveau('Niveau'),
  @JsonValue('Section')
  section('Section'),
  @JsonValue('Td')
  td('Td'),
  @JsonValue('Classe')
  classe('Classe'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const TargetKind(this.json);

  factory TargetKind.fromJson(dynamic json) => values.firstWhere(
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
  static List<TargetKind> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
