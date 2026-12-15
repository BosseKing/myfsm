// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

@JsonEnum()
enum CommunityAction {
  @JsonValue('Validation')
  validation('Validation'),
  @JsonValue('Refus')
  refus('Refus'),
  @JsonValue('Suspension')
  suspension('Suspension'),
  @JsonValue('Reactivation')
  reactivation('Reactivation'),
  @JsonValue('Suppression')
  suppression('Suppression'),
  @JsonValue('Passation')
  passation('Passation'),
  @JsonValue('ChangementRole')
  changementRole('ChangementRole'),
  @JsonValue('RetraitMembre')
  retraitMembre('RetraitMembre'),
  @JsonValue('MasquageAutomatique')
  masquageAutomatique('MasquageAutomatique'),
  @JsonValue('Retrait')
  retrait('Retrait'),
  @JsonValue('Restauration')
  restauration('Restauration'),
  @JsonValue('Escalade')
  escalade('Escalade'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const CommunityAction(this.json);

  factory CommunityAction.fromJson(dynamic json) => values.firstWhere(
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
  static List<CommunityAction> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
