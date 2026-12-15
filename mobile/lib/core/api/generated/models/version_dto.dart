// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_file_dto.dart';
import 'person_ref.dart';

part 'version_dto.g.dart';

@JsonSerializable()
class VersionDto {
  const VersionDto({
    required this.id,
    required this.number,
    required this.submittedBy,
    required this.submittedAt,
    required this.dueAtSnapshot,
    required this.lateValue,
    required this.current,
    required this.files,
  });
  
  factory VersionDto.fromJson(Map<String, Object?> json) => _$VersionDtoFromJson(json);
  
  final String id;
  final int number;
  final PersonRef submittedBy;
  final DateTime submittedAt;
  final DateTime dueAtSnapshot;

  /// The name has been replaced because it contains a keyword. Original name: `late`.
  @JsonKey(name: 'late')
  final bool lateValue;
  final bool current;
  final List<CourseFileDto> files;

  Map<String, Object?> toJson() => _$VersionDtoToJson(this);
}
