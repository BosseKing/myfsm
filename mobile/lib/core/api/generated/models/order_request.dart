// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'order_request.g.dart';

@JsonSerializable()
class OrderRequest {
  const OrderRequest({
    required this.ids,
  });
  
  factory OrderRequest.fromJson(Map<String, Object?> json) => _$OrderRequestFromJson(json);
  
  final List<String> ids;

  Map<String, Object?> toJson() => _$OrderRequestToJson(this);
}
