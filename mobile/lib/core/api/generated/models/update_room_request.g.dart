// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'update_room_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UpdateRoomRequest _$UpdateRoomRequestFromJson(Map<String, dynamic> json) =>
    UpdateRoomRequest(
      building: json['building'] as String?,
      type: json['type'] == null ? null : RoomType.fromJson(json['type']),
      floor: (json['floor'] as num?)?.toInt(),
      capacity: (json['capacity'] as num?)?.toInt(),
      hidden: json['hidden'] as bool,
    );

Map<String, dynamic> _$UpdateRoomRequestToJson(UpdateRoomRequest instance) =>
    <String, dynamic>{
      'building': instance.building,
      'type': instance.type,
      'floor': instance.floor,
      'capacity': instance.capacity,
      'hidden': instance.hidden,
    };
