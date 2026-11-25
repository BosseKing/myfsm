// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'account_stats_response.g.dart';

/// Chiffres des comptes pour le tableau de bord. UnverifiedStudents : étudiants actifs pas encore vérifiés.///
/// NewThisWeek : comptes créés ces 7 derniers jours.
@JsonSerializable()
class AccountStatsResponse {
  const AccountStatsResponse({
    required this.total,
    required this.students,
    required this.delegates,
    required this.teachers,
    required this.admins,
    required this.verifiedStudents,
    required this.unverifiedStudents,
    required this.suspended,
    required this.pendingInvitations,
    required this.newThisWeek,
    required this.mustReselectGroup,
  });
  
  factory AccountStatsResponse.fromJson(Map<String, Object?> json) => _$AccountStatsResponseFromJson(json);
  
  final int total;
  final int students;
  final int delegates;
  final int teachers;
  final int admins;
  final int verifiedStudents;
  final int unverifiedStudents;
  final int suspended;
  final int pendingInvitations;
  final int newThisWeek;
  final int mustReselectGroup;

  Map<String, Object?> toJson() => _$AccountStatsResponseToJson(this);
}
