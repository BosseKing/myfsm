// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'person_card.dart';
import 'request_status.dart';

part 'request_dto.g.dart';

@JsonSerializable()
class RequestDto {
  const RequestDto({
    required this.id,
    required this.person,
    required this.message,
    required this.createdAt,
    required this.status,
  });
  
  factory RequestDto.fromJson(Map<String, Object?> json) => _$RequestDtoFromJson(json);
  
  final String id;
  final PersonCard person;
  final String? message;
  final DateTime createdAt;
  final RequestStatus status;

  Map<String, Object?> toJson() => _$RequestDtoToJson(this);
}
