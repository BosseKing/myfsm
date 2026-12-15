// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'like_state.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

LikeState _$LikeStateFromJson(Map<String, dynamic> json) => LikeState(
  likeCount: (json['likeCount'] as num).toInt(),
  likedByMe: json['likedByMe'] as bool,
);

Map<String, dynamic> _$LikeStateToJson(LikeState instance) => <String, dynamic>{
  'likeCount': instance.likeCount,
  'likedByMe': instance.likedByMe,
};
