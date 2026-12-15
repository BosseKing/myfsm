// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_seen_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedSeenResponse _$FeedSeenResponseFromJson(Map<String, dynamic> json) =>
    FeedSeenResponse(
      previousSeenAt: DateTime.parse(json['previousSeenAt'] as String),
      seenAt: DateTime.parse(json['seenAt'] as String),
    );

Map<String, dynamic> _$FeedSeenResponseToJson(FeedSeenResponse instance) =>
    <String, dynamic>{
      'previousSeenAt': instance.previousSeenAt.toIso8601String(),
      'seenAt': instance.seenAt.toIso8601String(),
    };
