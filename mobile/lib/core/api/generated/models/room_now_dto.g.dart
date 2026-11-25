// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_now_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomNowDto _$RoomNowDtoFromJson(Map<String, dynamic> json) => RoomNowDto(
  status: RoomDayStatus.fromJson(json['status']),
  period: json['period'] == null
      ? null
      : RoomPeriodDto.fromJson(json['period'] as Map<String, dynamic>),
  freeNow: json['freeNow'] as bool,
  reportCount: (json['reportCount'] as num).toInt(),
  reportedByMe: json['reportedByMe'] as bool,
  canReport: json['canReport'] as bool,
);

Map<String, dynamic> _$RoomNowDtoToJson(RoomNowDto instance) =>
    <String, dynamic>{
      'status': instance.status,
      'period': instance.period,
      'freeNow': instance.freeNow,
      'reportCount': instance.reportCount,
      'reportedByMe': instance.reportedByMe,
      'canReport': instance.canReport,
    };
