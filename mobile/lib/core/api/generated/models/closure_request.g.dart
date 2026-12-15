// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'closure_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ClosureRequest _$ClosureRequestFromJson(Map<String, dynamic> json) =>
    ClosureRequest(
      label: json['label'] as String,
      startDate: DateTime.parse(json['startDate'] as String),
      endDate: DateTime.parse(json['endDate'] as String),
    );

Map<String, dynamic> _$ClosureRequestToJson(ClosureRequest instance) =>
    <String, dynamic>{
      'label': instance.label,
      'startDate': instance.startDate.toIso8601String(),
      'endDate': instance.endDate.toIso8601String(),
    };
