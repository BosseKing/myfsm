// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'classmate_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ClassmateResponse _$ClassmateResponseFromJson(Map<String, dynamic> json) =>
    ClassmateResponse(
      id: json['id'] as String,
      firstName: json['firstName'] as String,
      lastName: json['lastName'] as String,
      role: UserRole.fromJson(json['role']),
      isVerified: json['isVerified'] as bool,
      verificationMethod: json['verificationMethod'] == null
          ? null
          : VerificationMethod.fromJson(json['verificationMethod']),
      createdAt: DateTime.parse(json['createdAt'] as String),
    );

Map<String, dynamic> _$ClassmateResponseToJson(ClassmateResponse instance) =>
    <String, dynamic>{
      'id': instance.id,
      'firstName': instance.firstName,
      'lastName': instance.lastName,
      'role': instance.role,
      'isVerified': instance.isVerified,
      'verificationMethod': instance.verificationMethod,
      'createdAt': instance.createdAt.toIso8601String(),
    };
