// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'publish_grades_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PublishGradesRequest _$PublishGradesRequestFromJson(
  Map<String, dynamic> json,
) => PublishGradesRequest(
  userIds: (json['userIds'] as List<dynamic>?)
      ?.map((e) => e as String)
      .toList(),
);

Map<String, dynamic> _$PublishGradesRequestToJson(
  PublishGradesRequest instance,
) => <String, dynamic>{'userIds': instance.userIds};
