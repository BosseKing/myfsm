// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'submission_row.dart';
import 'version_dto.dart';

part 'submission_view.g.dart';

@JsonSerializable()
class SubmissionView {
  const SubmissionView({
    required this.row,
    required this.versions,
  });
  
  factory SubmissionView.fromJson(Map<String, Object?> json) => _$SubmissionViewFromJson(json);
  
  final SubmissionRow row;
  final List<VersionDto> versions;

  Map<String, Object?> toJson() => _$SubmissionViewToJson(this);
}
