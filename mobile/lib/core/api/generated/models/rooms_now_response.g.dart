// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'rooms_now_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomsNowResponse _$RoomsNowResponseFromJson(Map<String, dynamic> json) =>
    RoomsNowResponse(
      status: RoomDayStatus.fromJson(json['status']),
      date: DateTime.parse(json['date'] as String),
      time: json['time'] as String,
      period: json['period'] == null
          ? null
          : RoomPeriodDto.fromJson(json['period'] as Map<String, dynamic>),
      closureLabel: json['closureLabel'] as String?,
      syncedAt: json['syncedAt'] == null
          ? null
          : DateTime.parse(json['syncedAt'] as String),
      favorites: (json['favorites'] as List<dynamic>)
          .map((e) => FavoriteRoomDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      rooms: (json['rooms'] as List<dynamic>)
          .map((e) => FreeRoomDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      canReport: json['canReport'] as bool,
    );

Map<String, dynamic> _$RoomsNowResponseToJson(RoomsNowResponse instance) =>
    <String, dynamic>{
      'status': instance.status,
      'date': instance.date.toIso8601String(),
      'time': instance.time,
      'period': instance.period,
      'closureLabel': instance.closureLabel,
      'syncedAt': instance.syncedAt?.toIso8601String(),
      'favorites': instance.favorites,
      'rooms': instance.rooms,
      'canReport': instance.canReport,
    };
