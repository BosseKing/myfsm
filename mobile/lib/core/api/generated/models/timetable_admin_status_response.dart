// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'timetable_auto_fetch_dto.dart';
import 'timetable_version_dto.dart';

part 'timetable_admin_status_response.g.dart';

/// Current : Version affichée aux étudiants.<br />.///
/// Rejected : Dernier import bloqué par le garde-fou, s'il est plus récent que la version en vigueur.
@JsonSerializable()
class TimetableAdminStatusResponse {
  const TimetableAdminStatusResponse({
    required this.current,
    required this.rejected,
    required this.autoFetch,
  });
  
  factory TimetableAdminStatusResponse.fromJson(Map<String, Object?> json) => _$TimetableAdminStatusResponseFromJson(json);
  
  final TimetableVersionDto? current;
  final TimetableVersionDto? rejected;
  final TimetableAutoFetchDto autoFetch;

  Map<String, Object?> toJson() => _$TimetableAdminStatusResponseToJson(this);
}
