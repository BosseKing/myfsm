// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'admin_user_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AdminUserResponse _$AdminUserResponseFromJson(Map<String, dynamic> json) =>
    AdminUserResponse(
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
      verifiedByUserId: json['verifiedByUserId'] as String?,
      universityEmail: json['universityEmail'] as String?,
      group: json['group'] == null
          ? null
          : UserGroupResponse.fromJson(json['group'] as Map<String, dynamic>),
      mustReselectGroup: json['mustReselectGroup'] as bool,
      createdAt: DateTime.parse(json['createdAt'] as String),
      lastLoginAt: json['lastLoginAt'] == null
          ? null
          : DateTime.parse(json['lastLoginAt'] as String),
    );

Map<String, dynamic> _$AdminUserResponseToJson(AdminUserResponse instance) =>
    <String, dynamic>{
      'id': instance.id,
      'firstName': instance.firstName,
      'lastName': instance.lastName,
      'email': instance.email,
      'role': instance.role,
      'status': instance.status,
      'isVerified': instance.isVerified,
      'verificationMethod': instance.verificationMethod,
      'verifiedByUserId': instance.verifiedByUserId,
      'universityEmail': instance.universityEmail,
      'group': instance.group,
      'mustReselectGroup': instance.mustReselectGroup,
      'createdAt': instance.createdAt.toIso8601String(),
      'lastLoginAt': instance.lastLoginAt?.toIso8601String(),
    };
