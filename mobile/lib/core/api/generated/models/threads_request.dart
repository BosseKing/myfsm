// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'content_ref.dart';

part 'threads_request.g.dart';

@JsonSerializable()
class ThreadsRequest {
  const ThreadsRequest({
    required this.contents,
  });
  
  factory ThreadsRequest.fromJson(Map<String, Object?> json) => _$ThreadsRequestFromJson(json);
  
  final List<ContentRef> contents;

  Map<String, Object?> toJson() => _$ThreadsRequestToJson(this);
}
