// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Type réel d'un fichier, lu dans ses octets (jamais d'après l'extension).
@JsonEnum()
enum FileKind {
  @JsonValue('Pdf')
  pdf('Pdf'),
  @JsonValue('Jpeg')
  jpeg('Jpeg'),
  @JsonValue('Png')
  png('Png'),
  @JsonValue('Docx')
  docx('Docx'),
  @JsonValue('Pptx')
  pptx('Pptx'),
  @JsonValue('Zip')
  zip('Zip'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const FileKind(this.json);

  factory FileKind.fromJson(dynamic json) => values.firstWhere(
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
  static List<FileKind> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
