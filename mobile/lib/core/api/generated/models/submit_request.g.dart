// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'submit_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SubmitRequest _$SubmitRequestFromJson(Map<String, dynamic> json) =>
    SubmitRequest(
      fileIds: (json['fileIds'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$SubmitRequestToJson(SubmitRequest instance) =>
    <String, dynamic>{'fileIds': instance.fileIds};
