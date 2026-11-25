// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'profile_privacy.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProfilePrivacy _$ProfilePrivacyFromJson(Map<String, dynamic> json) =>
    ProfilePrivacy(
      requestPolicy: RequestPolicy.fromJson(json['requestPolicy']),
      connectionsVisibility: ConnectionsVisibility.fromJson(
        json['connectionsVisibility'],
      ),
    );

Map<String, dynamic> _$ProfilePrivacyToJson(ProfilePrivacy instance) =>
    <String, dynamic>{
      'requestPolicy': instance.requestPolicy,
      'connectionsVisibility': instance.connectionsVisibility,
    };
