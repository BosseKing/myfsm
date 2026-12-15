// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'feed_post_event.g.dart';

@JsonSerializable()
class FeedPostEvent {
  const FeedPostEvent({
    required this.startsAt,
    required this.place,
    required this.interestedCount,
    required this.interestedByMe,
  });
  
  factory FeedPostEvent.fromJson(Map<String, Object?> json) => _$FeedPostEventFromJson(json);
  
  final DateTime startsAt;
  final String? place;
  final int interestedCount;
  final bool interestedByMe;

  Map<String, Object?> toJson() => _$FeedPostEventToJson(this);
}
