// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'like_state.g.dart';

@JsonSerializable()
class LikeState {
  const LikeState({
    required this.likeCount,
    required this.likedByMe,
  });
  
  factory LikeState.fromJson(Map<String, Object?> json) => _$LikeStateFromJson(json);
  
  final int likeCount;
  final bool likedByMe;

  Map<String, Object?> toJson() => _$LikeStateToJson(this);
}
