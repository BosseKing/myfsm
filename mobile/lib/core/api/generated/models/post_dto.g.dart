// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'post_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PostDto _$PostDtoFromJson(Map<String, dynamic> json) => PostDto(
  post: FeedPost.fromJson(json['post'] as Map<String, dynamic>),
  status: PostStatus.fromJson(json['status']),
  videoState: json['videoState'] == null
      ? null
      : VideoState.fromJson(json['videoState']),
  processingError: json['processingError'] as String?,
  isMine: json['isMine'] as bool,
  canEdit: json['canEdit'] as bool,
  canDelete: json['canDelete'] as bool,
  canReport: json['canReport'] as bool,
  reportedByMe: json['reportedByMe'] as bool,
  canModerate: json['canModerate'] as bool,
);

Map<String, dynamic> _$PostDtoToJson(PostDto instance) => <String, dynamic>{
  'post': instance.post,
  'status': instance.status,
  'videoState': instance.videoState,
  'processingError': instance.processingError,
  'isMine': instance.isMine,
  'canEdit': instance.canEdit,
  'canDelete': instance.canDelete,
  'canReport': instance.canReport,
  'reportedByMe': instance.reportedByMe,
  'canModerate': instance.canModerate,
};
