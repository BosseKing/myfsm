// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkSummary _$NetworkSummaryFromJson(Map<String, dynamic> json) =>
    NetworkSummary(
      receivedRequests: (json['receivedRequests'] as num).toInt(),
      connections: (json['connections'] as num).toInt(),
    );

Map<String, dynamic> _$NetworkSummaryToJson(NetworkSummary instance) =>
    <String, dynamic>{
      'receivedRequests': instance.receivedRequests,
      'connections': instance.connections,
    };
