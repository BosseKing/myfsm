// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'subscription_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SubscriptionRequest _$SubscriptionRequestFromJson(Map<String, dynamic> json) =>
    SubscriptionRequest(
      endpoint: json['endpoint'] as String,
      p256dh: json['p256dh'] as String,
      auth: json['auth'] as String,
      label: json['label'] as String?,
    );

Map<String, dynamic> _$SubscriptionRequestToJson(
  SubscriptionRequest instance,
) => <String, dynamic>{
  'endpoint': instance.endpoint,
  'p256dh': instance.p256dh,
  'auth': instance.auth,
  'label': instance.label,
};
