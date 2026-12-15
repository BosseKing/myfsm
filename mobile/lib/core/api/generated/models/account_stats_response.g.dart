// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'account_stats_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AccountStatsResponse _$AccountStatsResponseFromJson(
  Map<String, dynamic> json,
) => AccountStatsResponse(
  total: (json['total'] as num).toInt(),
  students: (json['students'] as num).toInt(),
  delegates: (json['delegates'] as num).toInt(),
  teachers: (json['teachers'] as num).toInt(),
  admins: (json['admins'] as num).toInt(),
  verifiedStudents: (json['verifiedStudents'] as num).toInt(),
  unverifiedStudents: (json['unverifiedStudents'] as num).toInt(),
  suspended: (json['suspended'] as num).toInt(),
  pendingInvitations: (json['pendingInvitations'] as num).toInt(),
  newThisWeek: (json['newThisWeek'] as num).toInt(),
  mustReselectGroup: (json['mustReselectGroup'] as num).toInt(),
);

Map<String, dynamic> _$AccountStatsResponseToJson(
  AccountStatsResponse instance,
) => <String, dynamic>{
  'total': instance.total,
  'students': instance.students,
  'delegates': instance.delegates,
  'teachers': instance.teachers,
  'admins': instance.admins,
  'verifiedStudents': instance.verifiedStudents,
  'unverifiedStudents': instance.unverifiedStudents,
  'suspended': instance.suspended,
  'pendingInvitations': instance.pendingInvitations,
  'newThisWeek': instance.newThisWeek,
  'mustReselectGroup': instance.mustReselectGroup,
};
