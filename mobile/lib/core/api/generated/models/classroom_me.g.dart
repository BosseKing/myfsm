// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'classroom_me.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ClassroomMe _$ClassroomMeFromJson(Map<String, dynamic> json) => ClassroomMe(
  enabled: json['enabled'] as bool,
  isPilot: json['isPilot'] as bool,
  canCreate: json['canCreate'] as bool,
  showNav: json['showNav'] as bool,
  isAdmin: json['isAdmin'] as bool,
);

Map<String, dynamic> _$ClassroomMeToJson(ClassroomMe instance) =>
    <String, dynamic>{
      'enabled': instance.enabled,
      'isPilot': instance.isPilot,
      'canCreate': instance.canCreate,
      'showNav': instance.showNav,
      'isAdmin': instance.isAdmin,
    };
