// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_day_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomDayDto _$RoomDayDtoFromJson(Map<String, dynamic> json) => RoomDayDto(
  date: DateTime.parse(json['date'] as String),
  dayOfWeek: (json['dayOfWeek'] as num).toInt(),
  inPeriod: json['inPeriod'] as bool,
  closure: json['closure'] as String?,
  sessions: (json['sessions'] as List<dynamic>)
      .map((e) => RoomSessionDto.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$RoomDayDtoToJson(RoomDayDto instance) =>
    <String, dynamic>{
      'date': instance.date.toIso8601String(),
      'dayOfWeek': instance.dayOfWeek,
      'inPeriod': instance.inPeriod,
      'closure': instance.closure,
      'sessions': instance.sessions,
    };
