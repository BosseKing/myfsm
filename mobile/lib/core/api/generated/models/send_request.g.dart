// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'send_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SendRequest _$SendRequestFromJson(Map<String, dynamic> json) => SendRequest(
  userId: json['userId'] as String,
  message: json['message'] as String?,
);

Map<String, dynamic> _$SendRequestToJson(SendRequest instance) =>
    <String, dynamic>{'userId': instance.userId, 'message': instance.message};
