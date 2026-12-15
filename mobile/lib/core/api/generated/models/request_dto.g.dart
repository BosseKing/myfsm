// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'request_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RequestDto _$RequestDtoFromJson(Map<String, dynamic> json) => RequestDto(
  id: json['id'] as String,
  person: PersonCard.fromJson(json['person'] as Map<String, dynamic>),
  message: json['message'] as String?,
  createdAt: DateTime.parse(json['createdAt'] as String),
  status: RequestStatus.fromJson(json['status']),
);

Map<String, dynamic> _$RequestDtoToJson(RequestDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'person': instance.person,
      'message': instance.message,
      'createdAt': instance.createdAt.toIso8601String(),
      'status': instance.status,
    };
