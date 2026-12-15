// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_filters_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomFiltersResponse _$RoomFiltersResponseFromJson(Map<String, dynamic> json) =>
    RoomFiltersResponse(
      buildings: (json['buildings'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      types: (json['types'] as List<dynamic>).map(RoomType.fromJson).toList(),
      periods: (json['periods'] as List<dynamic>)
          .map((e) => RoomPeriodDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      validFrom: json['validFrom'] == null
          ? null
          : DateTime.parse(json['validFrom'] as String),
      validTo: json['validTo'] == null
          ? null
          : DateTime.parse(json['validTo'] as String),
      today: DateTime.parse(json['today'] as String),
      syncedAt: json['syncedAt'] == null
          ? null
          : DateTime.parse(json['syncedAt'] as String),
      rooms: (json['rooms'] as List<dynamic>)
          .map((e) => RoomDto.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$RoomFiltersResponseToJson(
  RoomFiltersResponse instance,
) => <String, dynamic>{
  'buildings': instance.buildings,
  'types': instance.types,
  'periods': instance.periods,
  'validFrom': instance.validFrom?.toIso8601String(),
  'validTo': instance.validTo?.toIso8601String(),
  'today': instance.today.toIso8601String(),
  'syncedAt': instance.syncedAt?.toIso8601String(),
  'rooms': instance.rooms,
};
