// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_summary.dart';

part 'admin_announcement_page.g.dart';

/// Toutes les annonces (admin) : Status null = toutes sauf supprimées ; Expired : expirées seulement.
@JsonSerializable()
class AdminAnnouncementPage {
  const AdminAnnouncementPage({
    required this.items,
    required this.total,
    required this.page,
    required this.pageSize,
  });
  
  factory AdminAnnouncementPage.fromJson(Map<String, Object?> json) => _$AdminAnnouncementPageFromJson(json);
  
  final List<AnnouncementSummary> items;
  final int total;
  final int page;
  final int pageSize;

  Map<String, Object?> toJson() => _$AdminAnnouncementPageToJson(this);
}
