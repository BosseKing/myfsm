// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'timetable_info_dto.g.dart';

/// FirstWeek : Lundi de la première semaine valide.<br />.///
/// LastWeek : Lundi de la dernière semaine valide (null : fin non publiée).
@JsonSerializable()
class TimetableInfoDto {
  const TimetableInfoDto({
    required this.label,
    required this.validFrom,
    required this.validTo,
    required this.syncedAt,
    required this.firstWeek,
    required this.lastWeek,
  });
  
  factory TimetableInfoDto.fromJson(Map<String, Object?> json) => _$TimetableInfoDtoFromJson(json);
  
  final String label;
  final DateTime? validFrom;
  final DateTime? validTo;
  final DateTime syncedAt;
  final DateTime firstWeek;
  final DateTime? lastWeek;

  Map<String, Object?> toJson() => _$TimetableInfoDtoToJson(this);
}
