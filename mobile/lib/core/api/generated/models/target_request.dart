// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'target_kind.dart';

part 'target_request.g.dart';

/// Cible demandée. Fac : rien ; Filiere : Program ; Niveau : + Level ; Section : + Section ; Td : + Td ; Classe : GroupId.
@JsonSerializable()
class TargetRequest {
  const TargetRequest({
    required this.kind,
    required this.program,
    required this.level,
    required this.section,
    required this.td,
    required this.groupId,
  });
  
  factory TargetRequest.fromJson(Map<String, Object?> json) => _$TargetRequestFromJson(json);
  
  final TargetKind kind;
  final String? program;
  final int? level;
  final String? section;
  final int? td;
  final String? groupId;

  Map<String, Object?> toJson() => _$TargetRequestToJson(this);
}
