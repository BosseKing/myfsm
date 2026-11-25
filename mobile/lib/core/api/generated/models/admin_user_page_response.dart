// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'admin_user_response.dart';

part 'admin_user_page_response.g.dart';

@JsonSerializable()
class AdminUserPageResponse {
  const AdminUserPageResponse({
    required this.items,
    required this.page,
    required this.pageSize,
    required this.totalCount,
  });
  
  factory AdminUserPageResponse.fromJson(Map<String, Object?> json) => _$AdminUserPageResponseFromJson(json);
  
  final List<AdminUserResponse> items;
  final int page;
  final int pageSize;
  final int totalCount;

  Map<String, Object?> toJson() => _$AdminUserPageResponseToJson(this);
}
