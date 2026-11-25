// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/auth_response.dart';
import '../models/confirm_university_verification_request.dart';
import '../models/start_university_verification_request.dart';
import '../models/verification_code_sent_response.dart';

part 'verification_client.g.dart';

@RestApi()
abstract class VerificationClient {
  factory VerificationClient(Dio dio, {String? baseUrl}) = _VerificationClient;

  /// Envoie (ou renvoie, 60 s minimum entre deux envois) un code à 6 chiffres sur l'adresse @fsm.u-monastir.tn.
  @POST('/api/verification/university-email')
  Future<VerificationCodeSentResponse> sendUniversityVerificationCode({
    @Body() required StartUniversityVerificationRequest body,
  });

  /// Valide le code (15 min, 5 essais). Renvoie de nouveaux tokens avec verified=true.
  @POST('/api/verification/university-email/confirm')
  Future<AuthResponse> confirmUniversityVerification({
    @Body() required ConfirmUniversityVerificationRequest body,
  });
}
