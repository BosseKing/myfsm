// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'favorite_room_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FavoriteRoomDto _$FavoriteRoomDtoFromJson(Map<String, dynamic> json) =>
    FavoriteRoomDto(
      room: RoomDto.fromJson(json['room'] as Map<String, dynamic>),
      free: json['free'] as bool,
      until: json['until'] as String?,
      subject: json['subject'] as String?,
    );

Map<String, dynamic> _$FavoriteRoomDtoToJson(FavoriteRoomDto instance) =>
    <String, dynamic>{
      'room': instance.room,
      'free': instance.free,
      'until': instance.until,
      'subject': instance.subject,
    };
