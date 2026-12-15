// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'send_result.g.dart';

/// Connected : la personne m'avait déjà envoyé une demande, la connexion est faite (demandes croisées).
@JsonSerializable()
class SendResult {
  const SendResult({
    required this.requestId,
    required this.connected,
  });
  
  factory SendResult.fromJson(Map<String, Object?> json) => _$SendResultFromJson(json);
  
  final String? requestId;
  final bool connected;

  Map<String, Object?> toJson() => _$SendResultToJson(this);
}
