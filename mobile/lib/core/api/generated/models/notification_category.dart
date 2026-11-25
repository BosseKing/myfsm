// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

/// Catégories réglables (dans l'appli / push / désactivé). Compte et Modération ne se désactivent pas.
@JsonEnum()
enum NotificationCategory {
  @JsonValue('DemandesConnexion')
  demandesConnexion('DemandesConnexion'),
  @JsonValue('ActiviteReseau')
  activiteReseau('ActiviteReseau'),
  @JsonValue('Commentaires')
  commentaires('Commentaires'),
  @JsonValue('Invitations')
  invitations('Invitations'),
  @JsonValue('ClubsGroupes')
  clubsGroupes('ClubsGroupes'),
  @JsonValue('Annonces')
  annonces('Annonces'),
  @JsonValue('AnnoncesImportantes')
  annoncesImportantes('AnnoncesImportantes'),
  @JsonValue('Rappels')
  rappels('Rappels'),
  @JsonValue('Moderation')
  moderation('Moderation'),
  @JsonValue('Compte')
  compte('Compte'),
  @JsonValue('CoursDevoirs')
  coursDevoirs('CoursDevoirs'),
  @JsonValue('CoursContenu')
  coursContenu('CoursContenu'),
  /// Default value for all unparsed values, allows backward compatibility when adding new values on the backend.
  $unknown(null);

  const NotificationCategory(this.json);

  factory NotificationCategory.fromJson(dynamic json) => values.firstWhere(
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
  static List<NotificationCategory> get $valuesDefined => values.where((value) => value != $unknown).toList();
}
