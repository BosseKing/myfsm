// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'extension_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ExtensionRequest _$ExtensionRequestFromJson(Map<String, dynamic> json) =>
    ExtensionRequest(
      userId: json['userId'] as String?,
      groupId: json['groupId'] as String?,
      due: json['due'] as String,
    );

Map<String, dynamic> _$ExtensionRequestToJson(ExtensionRequest instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'groupId': instance.groupId,
      'due': instance.due,
    };
