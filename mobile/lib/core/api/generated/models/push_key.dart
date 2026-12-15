// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'push_key.g.dart';

@JsonSerializable()
class PushKey {
  const PushKey({
    required this.publicKey,
  });
  
  factory PushKey.fromJson(Map<String, Object?> json) => _$PushKeyFromJson(json);
  
  final String? publicKey;

  Map<String, Object?> toJson() => _$PushKeyToJson(this);
}
