// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'submission_view.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SubmissionView _$SubmissionViewFromJson(Map<String, dynamic> json) =>
    SubmissionView(
      row: SubmissionRow.fromJson(json['row'] as Map<String, dynamic>),
      versions: (json['versions'] as List<dynamic>)
          .map((e) => VersionDto.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$SubmissionViewToJson(SubmissionView instance) =>
    <String, dynamic>{'row': instance.row, 'versions': instance.versions};
