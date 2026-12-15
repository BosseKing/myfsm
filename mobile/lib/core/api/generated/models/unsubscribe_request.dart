// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'unsubscribe_request.g.dart';

@JsonSerializable()
class UnsubscribeRequest {
  const UnsubscribeRequest({
    required this.endpoint,
  });
  
  factory UnsubscribeRequest.fromJson(Map<String, Object?> json) => _$UnsubscribeRequestFromJson(json);
  
  final String endpoint;

  Map<String, Object?> toJson() => _$UnsubscribeRequestToJson(this);
}
