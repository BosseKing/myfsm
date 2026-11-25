// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_period_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomPeriodDto _$RoomPeriodDtoFromJson(Map<String, dynamic> json) =>
    RoomPeriodDto(
      number: (json['number'] as num).toInt(),
      start: json['start'] as String,
      end: json['end'] as String,
    );

Map<String, dynamic> _$RoomPeriodDtoToJson(RoomPeriodDto instance) =>
    <String, dynamic>{
      'number': instance.number,
      'start': instance.start,
      'end': instance.end,
    };
