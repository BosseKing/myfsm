// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'rooms_search_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomsSearchResponse _$RoomsSearchResponseFromJson(Map<String, dynamic> json) =>
    RoomsSearchResponse(
      status: RoomDayStatus.fromJson(json['status']),
      date: DateTime.parse(json['date'] as String),
      periods: (json['periods'] as List<dynamic>)
          .map((e) => RoomPeriodDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      closureLabel: json['closureLabel'] as String?,
      syncedAt: json['syncedAt'] == null
          ? null
          : DateTime.parse(json['syncedAt'] as String),
      rooms: (json['rooms'] as List<dynamic>)
          .map((e) => FreeRoomDto.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$RoomsSearchResponseToJson(
  RoomsSearchResponse instance,
) => <String, dynamic>{
  'status': instance.status,
  'date': instance.date.toIso8601String(),
  'periods': instance.periods,
  'closureLabel': instance.closureLabel,
  'syncedAt': instance.syncedAt?.toIso8601String(),
  'rooms': instance.rooms,
};
