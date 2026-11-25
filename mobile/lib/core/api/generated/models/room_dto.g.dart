// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomDto _$RoomDtoFromJson(Map<String, dynamic> json) => RoomDto(
  key: json['key'] as String,
  name: json['name'] as String,
  building: json['building'] as String?,
  type: RoomType.fromJson(json['type']),
  floor: (json['floor'] as num?)?.toInt(),
  capacity: (json['capacity'] as num?)?.toInt(),
);

Map<String, dynamic> _$RoomDtoToJson(RoomDto instance) => <String, dynamic>{
  'key': instance.key,
  'name': instance.name,
  'building': instance.building,
  'type': instance.type,
  'floor': instance.floor,
  'capacity': instance.capacity,
};
