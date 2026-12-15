// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Ce que l'écran doit afficher.
@JsonEnum()
enum MyTimetableStatus {
  @JsonValue('available')
  available('available'),
  @JsonValue('not_synced')
  notSynced('not_synced'),
  @JsonValue('no_group')
  noGroup('no_group'),
  @JsonValue('not_applicable')
  notApplicable('not_applicable'),
  @JsonValue('out_of_period')
  outOfPeriod('out_of_period'),
  @JsonValue('no_sessions')
  noSessions('no_sessions'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const MyTimetableStatus(this.json);

  factory MyTimetableStatus.fromJson(dynamic json) => values.firstWhere(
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
  static List<MyTimetableStatus> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
