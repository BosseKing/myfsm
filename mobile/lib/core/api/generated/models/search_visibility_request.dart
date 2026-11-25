// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'search_visibility_request.g.dart';

/// « Ne pas apparaître dans les recherches ».
@JsonSerializable()
class SearchVisibilityRequest {
  const SearchVisibilityRequest({
    required this.hidden,
  });
  
  factory SearchVisibilityRequest.fromJson(Map<String, Object?> json) => _$SearchVisibilityRequestFromJson(json);
  
  final bool hidden;

  Map<String, Object?> toJson() => _$SearchVisibilityRequestToJson(this);
}
