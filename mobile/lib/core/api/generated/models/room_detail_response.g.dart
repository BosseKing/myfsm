// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_detail_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomDetailResponse _$RoomDetailResponseFromJson(Map<String, dynamic> json) =>
    RoomDetailResponse(
      room: RoomDto.fromJson(json['room'] as Map<String, dynamic>),
      isFavorite: json['isFavorite'] as bool,
      syncedAt: json['syncedAt'] == null
          ? null
          : DateTime.parse(json['syncedAt'] as String),
      monday: DateTime.parse(json['monday'] as String),
      parity: WeekLetter.fromJson(json['parity']),
      today: DateTime.parse(json['today'] as String),
      periods: (json['periods'] as List<dynamic>)
          .map((e) => RoomPeriodDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      days: (json['days'] as List<dynamic>)
          .map((e) => RoomDayDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      now: RoomNowDto.fromJson(json['now'] as Map<String, dynamic>),
    );

Map<String, dynamic> _$RoomDetailResponseToJson(RoomDetailResponse instance) =>
    <String, dynamic>{
      'room': instance.room,
      'isFavorite': instance.isFavorite,
      'syncedAt': instance.syncedAt?.toIso8601String(),
      'monday': instance.monday.toIso8601String(),
      'parity': instance.parity,
      'today': instance.today.toIso8601String(),
      'periods': instance.periods,
      'days': instance.days,
      'now': instance.now,
    };
