// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'admin_room_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AdminRoomDto _$AdminRoomDtoFromJson(Map<String, dynamic> json) => AdminRoomDto(
  key: json['key'] as String,
  name: json['name'] as String,
  edupageId: json['edupageId'] as String?,
  autoBuilding: json['autoBuilding'] as String?,
  autoType: RoomType.fromJson(json['autoType']),
  autoFloor: (json['autoFloor'] as num?)?.toInt(),
  building: json['building'] as String?,
  type: json['type'] == null ? null : RoomType.fromJson(json['type']),
  floor: (json['floor'] as num?)?.toInt(),
  capacity: (json['capacity'] as num?)?.toInt(),
  hidden: json['hidden'] as bool,
  adminUpdatedAt: json['adminUpdatedAt'] == null
      ? null
      : DateTime.parse(json['adminUpdatedAt'] as String),
  adminUpdatedBy: json['adminUpdatedBy'] as String?,
  sessionsPerWeek: (json['sessionsPerWeek'] as num).toInt(),
  lastSeenAt: DateTime.parse(json['lastSeenAt'] as String),
);

Map<String, dynamic> _$AdminRoomDtoToJson(AdminRoomDto instance) =>
    <String, dynamic>{
      'key': instance.key,
      'name': instance.name,
      'edupageId': instance.edupageId,
      'autoBuilding': instance.autoBuilding,
      'autoType': instance.autoType,
      'autoFloor': instance.autoFloor,
      'building': instance.building,
      'type': instance.type,
      'floor': instance.floor,
      'capacity': instance.capacity,
      'hidden': instance.hidden,
      'adminUpdatedAt': instance.adminUpdatedAt?.toIso8601String(),
      'adminUpdatedBy': instance.adminUpdatedBy,
      'sessionsPerWeek': instance.sessionsPerWeek,
      'lastSeenAt': instance.lastSeenAt.toIso8601String(),
    };
