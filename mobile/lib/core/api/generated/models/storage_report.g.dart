// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'storage_report.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

StorageReport _$StorageReportFromJson(Map<String, dynamic> json) =>
    StorageReport(
      totalBytes: (json['totalBytes'] as num).toInt(),
      quotaBytes: (json['quotaBytes'] as num).toInt(),
      ratio: (json['ratio'] as num).toDouble(),
      alert: json['alert'] as bool,
      areas: (json['areas'] as List<dynamic>)
          .map((e) => StorageArea.fromJson(e as Map<String, dynamic>))
          .toList(),
      courses: (json['courses'] as List<dynamic>)
          .map((e) => CourseStorage.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$StorageReportToJson(StorageReport instance) =>
    <String, dynamic>{
      'totalBytes': instance.totalBytes,
      'quotaBytes': instance.quotaBytes,
      'ratio': instance.ratio,
      'alert': instance.alert,
      'areas': instance.areas,
      'courses': instance.courses,
    };
