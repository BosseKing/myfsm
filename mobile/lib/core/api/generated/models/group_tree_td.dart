// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_tree_tp.dart';

part 'group_tree_td.g.dart';

/// Td est null pour une classe sans TD (ex : MPITC1). Section : A, B, C… ou parcours (info, maths) ;.///
/// les numéros de TD sont uniques au sein d'un niveau, toutes sections confondues.
@JsonSerializable()
class GroupTreeTd {
  const GroupTreeTd({
    required this.td,
    required this.section,
    required this.tps,
  });
  
  factory GroupTreeTd.fromJson(Map<String, Object?> json) => _$GroupTreeTdFromJson(json);
  
  final int? td;
  final String? section;
  final List<GroupTreeTp> tps;

  Map<String, Object?> toJson() => _$GroupTreeTdToJson(this);
}
