// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_summary.dart';
import 'feed_item.dart';

part 'feed_page.g.dart';

/// Pinned : 3 épinglées au plus (première page seulement). NextCursor : à repasser pour la page suivante (null : fin).///
/// Since : date de la visite précédente utilisée pour « Nouveau » (à repasser avec le curseur).
@JsonSerializable()
class FeedPage {
  const FeedPage({
    required this.pinned,
    required this.items,
    required this.nextCursor,
    required this.since,
    required this.hasClass,
  });
  
  factory FeedPage.fromJson(Map<String, Object?> json) => _$FeedPageFromJson(json);
  
  final List<AnnouncementSummary> pinned;
  final List<FeedItem> items;
  final DateTime? nextCursor;
  final DateTime since;
  final bool hasClass;

  Map<String, Object?> toJson() => _$FeedPageToJson(this);
}
