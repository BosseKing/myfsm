// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'privacy_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PrivacyRequest _$PrivacyRequestFromJson(Map<String, dynamic> json) =>
    PrivacyRequest(
      requestPolicy: RequestPolicy.fromJson(json['requestPolicy']),
      connectionsVisibility: ConnectionsVisibility.fromJson(
        json['connectionsVisibility'],
      ),
    );

Map<String, dynamic> _$PrivacyRequestToJson(PrivacyRequest instance) =>
    <String, dynamic>{
      'requestPolicy': instance.requestPolicy,
      'connectionsVisibility': instance.connectionsVisibility,
    };
