// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_storage.dart';
import 'storage_area.dart';

part 'storage_report.g.dart';

@JsonSerializable()
class StorageReport {
  const StorageReport({
    required this.totalBytes,
    required this.quotaBytes,
    required this.ratio,
    required this.alert,
    required this.areas,
    required this.courses,
  });
  
  factory StorageReport.fromJson(Map<String, Object?> json) => _$StorageReportFromJson(json);
  
  final int totalBytes;
  final int quotaBytes;
  final double ratio;
  final bool alert;
  final List<StorageArea> areas;
  final List<CourseStorage> courses;

  Map<String, Object?> toJson() => _$StorageReportToJson(this);
}
