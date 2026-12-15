// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'my_timetable_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MyTimetableResponse _$MyTimetableResponseFromJson(Map<String, dynamic> json) =>
    MyTimetableResponse(
      status: MyTimetableStatus.fromJson(json['status']),
      group: json['group'] == null
          ? null
          : TimetableGroupDto.fromJson(json['group'] as Map<String, dynamic>),
      timetable: json['timetable'] == null
          ? null
          : TimetableInfoDto.fromJson(
              json['timetable'] as Map<String, dynamic>,
            ),
      week: json['week'] == null
          ? null
          : TimetableWeekDto.fromJson(json['week'] as Map<String, dynamic>),
      periods: (json['periods'] as List<dynamic>)
          .map((e) => TimetablePeriodDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      days: (json['days'] as List<dynamic>)
          .map((e) => TimetableDayDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      syncInProgress: json['syncInProgress'] as bool? ?? false,
      autoFetchStopped: json['autoFetchStopped'] as bool? ?? false,
    );

Map<String, dynamic> _$MyTimetableResponseToJson(
  MyTimetableResponse instance,
) => <String, dynamic>{
  'status': instance.status,
  'group': instance.group,
  'timetable': instance.timetable,
  'week': instance.week,
  'periods': instance.periods,
  'days': instance.days,
  'syncInProgress': instance.syncInProgress,
  'autoFetchStopped': instance.autoFetchStopped,
};
