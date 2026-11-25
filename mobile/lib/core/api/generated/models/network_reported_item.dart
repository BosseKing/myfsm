// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'network_report_target.dart';
import 'person_card.dart';

part 'network_reported_item.g.dart';

/// Contenu signalé (file de l'administration).<br />.///
/// Preview : texte de la publication, du commentaire ou bio du profil ; ImageUrl : photo, bannière ou première image.<br />.///
/// State : état actuel (Visible, Masquee…).
@JsonSerializable()
class NetworkReportedItem {
  const NetworkReportedItem({
    required this.targetType,
    required this.targetId,
    required this.person,
    required this.preview,
    required this.imageUrl,
    required this.state,
    required this.reportCount,
    required this.reasons,
    required this.comments,
    required this.lastReportAt,
    required this.postId,
  });
  
  factory NetworkReportedItem.fromJson(Map<String, Object?> json) => _$NetworkReportedItemFromJson(json);
  
  final NetworkReportTarget targetType;
  final String targetId;
  final PersonCard person;
  final String? preview;
  final String? imageUrl;
  final String state;
  final int reportCount;
  final List<String> reasons;
  final List<String> comments;
  final DateTime lastReportAt;
  final String? postId;

  Map<String, Object?> toJson() => _$NetworkReportedItemToJson(this);
}
