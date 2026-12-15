// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/auth_response.dart';
import '../models/change_password_request.dart';
import '../models/current_user_response.dart';
import '../models/forgot_password_request.dart';
import '../models/login_request.dart';
import '../models/register_request.dart';
import '../models/reset_password_request.dart';

part 'auth_client.g.dart';

@RestApi()
abstract class AuthClient {
  factory AuthClient(Dio dio, {String? baseUrl}) = _AuthClient;

  /// Inscription d'un étudiant (compte non vérifié, accès limité). Connecte directement.
  @POST('/api/auth/register')
  Future<AuthResponse> register({
    @Body() required RegisterRequest body,
  });

  /// Connexion par e-mail personnel + mot de passe. Pose le cookie du refresh token.
  @POST('/api/auth/login')
  Future<AuthResponse> login({
    @Body() required LoginRequest body,
  });

  /// Nouvel access token à partir du cookie de refresh (rotation du refresh token).
  @POST('/api/auth/refresh')
  Future<AuthResponse> refreshToken();

  /// Déconnecte l'appareil courant (révoque la session du cookie).
  @POST('/api/auth/logout')
  Future<void> logout();

  /// Déconnecte tous les appareils de l'utilisateur.
  @POST('/api/auth/logout-all')
  Future<void> logoutAllDevices();

  /// Profil de l'utilisateur connecté.
  @GET('/api/auth/me')
  Future<CurrentUserResponse> getCurrentUser();

  /// Envoie un code (valable 1 h) à l'e-mail personnel ou universitaire vérifié. Toujours 202.
  @POST('/api/auth/password/forgot')
  Future<void> forgotPassword({
    @Body() required ForgotPasswordRequest body,
  });

  /// Nouveau mot de passe avec le code reçu. Révoque toutes les sessions.
  @POST('/api/auth/password/reset')
  Future<void> resetPassword({
    @Body() required ResetPasswordRequest body,
  });

  /// Change le mot de passe (obligatoire si mustChangePassword). Déconnecte les autres appareils, renvoie de nouveaux tokens.
  @POST('/api/auth/password/change')
  Future<AuthResponse> changePassword({
    @Body() required ChangePasswordRequest body,
  });
}
