// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

@JsonEnum()
enum SubmissionStatus {
  @JsonValue('ARendre')
  aRendre('ARendre'),
  @JsonValue('Rendu')
  rendu('Rendu'),
  @JsonValue('RenduEnRetard')
  renduEnRetard('RenduEnRetard'),
  @JsonValue('NonRendu')
  nonRendu('NonRendu'),
  @JsonValue('Note')
  note('Note'),
  /// The name has been replaced because it contains a keyword. Original name: `null`.
  @JsonValue(null)
  valueNull(null),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const SubmissionStatus(this.json);

  factory SubmissionStatus.fromJson(dynamic json) => values.firstWhere(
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
  static List<SubmissionStatus> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
