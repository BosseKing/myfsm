// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'current_user_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CurrentUserResponse _$CurrentUserResponseFromJson(Map<String, dynamic> json) =>
    CurrentUserResponse(
      id: json['id'] as String,
      firstName: json['firstName'] as String,
      lastName: json['lastName'] as String,
      email: json['email'] as String,
      role: UserRole.fromJson(json['role']),
      status: UserStatus.fromJson(json['status']),
      isVerified: json['isVerified'] as bool,
      verificationMethod: json['verificationMethod'] == null
          ? null
          : VerificationMethod.fromJson(json['verificationMethod']),
      universityEmail: json['universityEmail'] as String?,
      group: json['group'] == null
          ? null
          : UserGroupResponse.fromJson(json['group'] as Map<String, dynamic>),
      mustReselectGroup: json['mustReselectGroup'] as bool,
      canChangeGroup: json['canChangeGroup'] as bool,
      nextGroupChangeAllowedAt: json['nextGroupChangeAllowedAt'] == null
          ? null
          : DateTime.parse(json['nextGroupChangeAllowedAt'] as String),
      mustChangePassword: json['mustChangePassword'] as bool,
      hideFromSearch: json['hideFromSearch'] as bool? ?? false,
    );

Map<String, dynamic> _$CurrentUserResponseToJson(
  CurrentUserResponse instance,
) => <String, dynamic>{
  'id': instance.id,
  'firstName': instance.firstName,
  'lastName': instance.lastName,
  'email': instance.email,
  'role': instance.role,
  'status': instance.status,
  'isVerified': instance.isVerified,
  'verificationMethod': instance.verificationMethod,
  'universityEmail': instance.universityEmail,
  'group': instance.group,
  'mustReselectGroup': instance.mustReselectGroup,
  'canChangeGroup': instance.canChangeGroup,
  'nextGroupChangeAllowedAt': instance.nextGroupChangeAllowedAt
      ?.toIso8601String(),
  'mustChangePassword': instance.mustChangePassword,
  'hideFromSearch': instance.hideFromSearch,
};
