// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'set_week_parity_request.g.dart';

/// Inverted : true : la semaine de référence devient la semaine B.
@JsonSerializable()
class SetWeekParityRequest {
  const SetWeekParityRequest({
    required this.inverted,
  });
  
  factory SetWeekParityRequest.fromJson(Map<String, Object?> json) => _$SetWeekParityRequestFromJson(json);
  
  final bool inverted;

  Map<String, Object?> toJson() => _$SetWeekParityRequestToJson(this);
}
