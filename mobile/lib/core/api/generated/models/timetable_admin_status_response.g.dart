// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_admin_status_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableAdminStatusResponse _$TimetableAdminStatusResponseFromJson(
  Map<String, dynamic> json,
) => TimetableAdminStatusResponse(
  current: json['current'] == null
      ? null
      : TimetableVersionDto.fromJson(json['current'] as Map<String, dynamic>),
  rejected: json['rejected'] == null
      ? null
      : TimetableVersionDto.fromJson(json['rejected'] as Map<String, dynamic>),
  autoFetch: TimetableAutoFetchDto.fromJson(
    json['autoFetch'] as Map<String, dynamic>,
  ),
);

Map<String, dynamic> _$TimetableAdminStatusResponseToJson(
  TimetableAdminStatusResponse instance,
) => <String, dynamic>{
  'current': instance.current,
  'rejected': instance.rejected,
  'autoFetch': instance.autoFetch,
};
