// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'free_room_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FreeRoomDto _$FreeRoomDtoFromJson(Map<String, dynamic> json) => FreeRoomDto(
  room: RoomDto.fromJson(json['room'] as Map<String, dynamic>),
  freeUntil: json['freeUntil'] as String?,
  reportCount: (json['reportCount'] as num).toInt(),
  reportedByMe: json['reportedByMe'] as bool,
  isFavorite: json['isFavorite'] as bool,
);

Map<String, dynamic> _$FreeRoomDtoToJson(FreeRoomDto instance) =>
    <String, dynamic>{
      'room': instance.room,
      'freeUntil': instance.freeUntil,
      'reportCount': instance.reportCount,
      'reportedByMe': instance.reportedByMe,
      'isFavorite': instance.isFavorite,
    };
