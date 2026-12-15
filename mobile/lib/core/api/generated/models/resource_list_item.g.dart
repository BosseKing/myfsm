// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_list_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceListItem _$ResourceListItemFromJson(Map<String, dynamic> json) =>
    ResourceListItem(
      id: json['id'] as String,
      title: json['title'] as String,
      type: ResourceType.fromJson(json['type']),
      subjectKey: json['subjectKey'] as String,
      subjectName: json['subjectName'] as String,
      program: json['program'] as String,
      level: (json['level'] as num).toInt(),
      examYear: (json['examYear'] as num?)?.toInt(),
      examSession: json['examSession'] == null
          ? null
          : ExamSession.fromJson(json['examSession']),
      uploader: json['uploader'] as String,
      uploaderIsTeacher: json['uploaderIsTeacher'] as bool,
      createdAt: DateTime.parse(json['createdAt'] as String),
      downloadCount: (json['downloadCount'] as num).toInt(),
      fileKind: FileKind.fromJson(json['fileKind']),
      fileSize: (json['fileSize'] as num).toInt(),
      pageCount: (json['pageCount'] as num?)?.toInt(),
      previewable: json['previewable'] as bool,
      status: ResourceStatus.fromJson(json['status']),
    );

Map<String, dynamic> _$ResourceListItemToJson(ResourceListItem instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'type': instance.type,
      'subjectKey': instance.subjectKey,
      'subjectName': instance.subjectName,
      'program': instance.program,
      'level': instance.level,
      'examYear': instance.examYear,
      'examSession': instance.examSession,
      'uploader': instance.uploader,
      'uploaderIsTeacher': instance.uploaderIsTeacher,
      'createdAt': instance.createdAt.toIso8601String(),
      'downloadCount': instance.downloadCount,
      'fileKind': instance.fileKind,
      'fileSize': instance.fileSize,
      'pageCount': instance.pageCount,
      'previewable': instance.previewable,
      'status': instance.status,
    };
