// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Appartenance : « je déclare, le club confirme » (club) ; demande ou invitation (groupe).
@JsonEnum()
enum Membership {
  @JsonValue('Aucun')
  aucun('Aucun'),
  @JsonValue('Declare')
  declare('Declare'),
  @JsonValue('Demande')
  demande('Demande'),
  @JsonValue('Invite')
  invite('Invite'),
  @JsonValue('Confirme')
  confirme('Confirme'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const Membership(this.json);

  factory Membership.fromJson(dynamic json) => values.firstWhere(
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
  static List<Membership> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
