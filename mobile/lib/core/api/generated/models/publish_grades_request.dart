// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'publish_grades_request.g.dart';

@JsonSerializable()
class PublishGradesRequest {
  const PublishGradesRequest({
    required this.userIds,
  });
  
  factory PublishGradesRequest.fromJson(Map<String, Object?> json) => _$PublishGradesRequestFromJson(json);
  
  final List<String>? userIds;

  Map<String, Object?> toJson() => _$PublishGradesRequestToJson(this);
}
