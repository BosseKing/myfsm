// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'owner_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OwnerRequest _$OwnerRequestFromJson(Map<String, dynamic> json) => OwnerRequest(
  userId: json['userId'] as String,
  reason: json['reason'] as String?,
);

Map<String, dynamic> _$OwnerRequestToJson(OwnerRequest instance) =>
    <String, dynamic>{'userId': instance.userId, 'reason': instance.reason};
