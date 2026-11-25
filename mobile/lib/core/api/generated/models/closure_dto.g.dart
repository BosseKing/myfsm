// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'closure_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ClosureDto _$ClosureDtoFromJson(Map<String, dynamic> json) => ClosureDto(
  id: json['id'] as String,
  label: json['label'] as String,
  startDate: DateTime.parse(json['startDate'] as String),
  endDate: DateTime.parse(json['endDate'] as String),
  createdBy: json['createdBy'] as String,
  createdAt: DateTime.parse(json['createdAt'] as String),
);

Map<String, dynamic> _$ClosureDtoToJson(ClosureDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'label': instance.label,
      'startDate': instance.startDate.toIso8601String(),
      'endDate': instance.endDate.toIso8601String(),
      'createdBy': instance.createdBy,
      'createdAt': instance.createdAt.toIso8601String(),
    };
