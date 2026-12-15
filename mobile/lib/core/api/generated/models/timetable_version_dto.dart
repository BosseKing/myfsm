// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'week_letter.dart';

part 'timetable_version_dto.g.dart';

/// Emploi du temps importé, côté admin (avec les chiffres du garde-fou).
@JsonSerializable()
class TimetableVersionDto {
  const TimetableVersionDto({
    required this.id,
    required this.edupageNumber,
    required this.label,
    required this.validFrom,
    required this.validTo,
    required this.fetchedAt,
    required this.appliedAt,
    required this.forcedByAdmin,
    required this.sessionCount,
    required this.classCount,
    required this.previousSessionCount,
    required this.rejectionReason,
    required this.weekAnchor,
    required this.parityInverted,
    required this.currentWeekParity,
  });
  
  factory TimetableVersionDto.fromJson(Map<String, Object?> json) => _$TimetableVersionDtoFromJson(json);
  
  final String id;
  final String edupageNumber;
  final String label;
  final DateTime? validFrom;
  final DateTime? validTo;
  final DateTime fetchedAt;
  final DateTime? appliedAt;
  final bool forcedByAdmin;
  final int sessionCount;
  final int classCount;
  final int? previousSessionCount;
  final String? rejectionReason;
  final DateTime weekAnchor;
  final bool parityInverted;
  final WeekLetter currentWeekParity;

  Map<String, Object?> toJson() => _$TimetableVersionDtoToJson(this);
}
