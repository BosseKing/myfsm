// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'threads_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ThreadsRequest _$ThreadsRequestFromJson(Map<String, dynamic> json) =>
    ThreadsRequest(
      contents: (json['contents'] as List<dynamic>)
          .map((e) => ContentRef.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$ThreadsRequestToJson(ThreadsRequest instance) =>
    <String, dynamic>{'contents': instance.contents};
