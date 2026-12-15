// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'person_card.dart';

part 'connection_dto.g.dart';

@JsonSerializable()
class ConnectionDto {
  const ConnectionDto({
    required this.person,
    required this.connectedAt,
  });
  
  factory ConnectionDto.fromJson(Map<String, Object?> json) => _$ConnectionDtoFromJson(json);
  
  final PersonCard person;
  final DateTime connectedAt;

  Map<String, Object?> toJson() => _$ConnectionDtoToJson(this);
}
