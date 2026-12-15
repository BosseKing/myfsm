// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'shared_resource.dart';

part 'profile_resources.g.dart';

@JsonSerializable()
class ProfileResources {
  const ProfileResources({
    required this.items,
    required this.total,
  });
  
  factory ProfileResources.fromJson(Map<String, Object?> json) => _$ProfileResourcesFromJson(json);
  
  final List<SharedResource> items;
  final int total;

  Map<String, Object?> toJson() => _$ProfileResourcesToJson(this);
}
