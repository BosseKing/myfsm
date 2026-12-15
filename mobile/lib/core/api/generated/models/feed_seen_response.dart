// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'feed_seen_response.g.dart';

@JsonSerializable()
class FeedSeenResponse {
  const FeedSeenResponse({
    required this.previousSeenAt,
    required this.seenAt,
  });
  
  factory FeedSeenResponse.fromJson(Map<String, Object?> json) => _$FeedSeenResponseFromJson(json);
  
  final DateTime previousSeenAt;
  final DateTime seenAt;

  Map<String, Object?> toJson() => _$FeedSeenResponseToJson(this);
}
