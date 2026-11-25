// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'transfer_request.g.dart';

@JsonSerializable()
class TransferRequest {
  const TransferRequest({
    required this.userId,
  });
  
  factory TransferRequest.fromJson(Map<String, Object?> json) => _$TransferRequestFromJson(json);
  
  final String userId;

  Map<String, Object?> toJson() => _$TransferRequestToJson(this);
}
