// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_post_event.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedPostEvent _$FeedPostEventFromJson(Map<String, dynamic> json) =>
    FeedPostEvent(
      startsAt: DateTime.parse(json['startsAt'] as String),
      place: json['place'] as String?,
      interestedCount: (json['interestedCount'] as num).toInt(),
      interestedByMe: json['interestedByMe'] as bool,
    );

Map<String, dynamic> _$FeedPostEventToJson(FeedPostEvent instance) =>
    <String, dynamic>{
      'startsAt': instance.startsAt.toIso8601String(),
      'place': instance.place,
      'interestedCount': instance.interestedCount,
      'interestedByMe': instance.interestedByMe,
    };
