// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Type de diplôme, pour regrouper les filières dans les listes.
@JsonEnum()
enum ProgramCategory {
  @JsonValue('CyclePreparatoire')
  cyclePreparatoire('CyclePreparatoire'),
  @JsonValue('Licence')
  licence('Licence'),
  @JsonValue('MastereProfessionnel')
  mastereProfessionnel('MastereProfessionnel'),
  @JsonValue('MastereRecherche')
  mastereRecherche('MastereRecherche'),
  @JsonValue('Autre')
  autre('Autre'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const ProgramCategory(this.json);

  factory ProgramCategory.fromJson(dynamic json) => values.firstWhere(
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
  static List<ProgramCategory> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
