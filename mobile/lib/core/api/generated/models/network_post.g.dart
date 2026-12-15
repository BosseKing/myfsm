// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_post.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkPost _$NetworkPostFromJson(Map<String, dynamic> json) => NetworkPost(
  id: json['id'] as String,
  author: NetworkAuthor.fromJson(json['author'] as Map<String, dynamic>),
  body: json['body'] as String,
  visibility: NetworkVisibility.fromJson(json['visibility']),
  images: (json['images'] as List<dynamic>)
      .map((e) => NetworkImage.fromJson(e as Map<String, dynamic>))
      .toList(),
  video: json['video'] == null
      ? null
      : NetworkVideo.fromJson(json['video'] as Map<String, dynamic>),
  likeCount: (json['likeCount'] as num).toInt(),
  likedByMe: json['likedByMe'] as bool,
  commentCount: (json['commentCount'] as num).toInt(),
  commentsEnabled: json['commentsEnabled'] as bool,
  status: NetworkPostStatus.fromJson(json['status']),
  isMine: json['isMine'] as bool,
  reportedByMe: json['reportedByMe'] as bool,
  createdAt: DateTime.parse(json['createdAt'] as String),
  editedAt: json['editedAt'] == null
      ? null
      : DateTime.parse(json['editedAt'] as String),
  isNew: json['isNew'] as bool,
  resources: (json['resources'] as List<dynamic>)
      .map((e) => ResourceLink.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$NetworkPostToJson(NetworkPost instance) =>
    <String, dynamic>{
      'id': instance.id,
      'author': instance.author,
      'body': instance.body,
      'visibility': instance.visibility,
      'images': instance.images,
      'video': instance.video,
      'likeCount': instance.likeCount,
      'likedByMe': instance.likedByMe,
      'commentCount': instance.commentCount,
      'commentsEnabled': instance.commentsEnabled,
      'status': instance.status,
      'isMine': instance.isMine,
      'reportedByMe': instance.reportedByMe,
      'createdAt': instance.createdAt.toIso8601String(),
      'editedAt': instance.editedAt?.toIso8601String(),
      'isNew': instance.isNew,
      'resources': instance.resources,
    };
