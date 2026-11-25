// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'classroom_me.g.dart';

@JsonSerializable()
class ClassroomMe {
  const ClassroomMe({
    required this.enabled,
    required this.isPilot,
    required this.canCreate,
    required this.showNav,
    required this.isAdmin,
  });
  
  factory ClassroomMe.fromJson(Map<String, Object?> json) => _$ClassroomMeFromJson(json);
  
  final bool enabled;
  final bool isPilot;
  final bool canCreate;
  final bool showNav;
  final bool isAdmin;

  Map<String, Object?> toJson() => _$ClassroomMeToJson(this);
}
