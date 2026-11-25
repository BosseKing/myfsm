// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'network_summary.g.dart';

/// Compteurs de l'onglet Réseau.
@JsonSerializable()
class NetworkSummary {
  const NetworkSummary({
    required this.receivedRequests,
    required this.connections,
  });
  
  factory NetworkSummary.fromJson(Map<String, Object?> json) => _$NetworkSummaryFromJson(json);
  
  final int receivedRequests;
  final int connections;

  Map<String, Object?> toJson() => _$NetworkSummaryToJson(this);
}
