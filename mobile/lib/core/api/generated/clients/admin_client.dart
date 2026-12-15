// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/academic_year_reset_response.dart';
import '../models/account_stats_response.dart';
import '../models/admin_user_page_response.dart';
import '../models/admin_user_response.dart';
import '../models/change_role_request.dart';
import '../models/invite_user_request.dart';
import '../models/user_role.dart';
import '../models/user_status.dart';

part 'admin_client.g.dart';

@RestApi()
abstract class AdminClient {
  factory AdminClient(Dio dio, {String? baseUrl}) = _AdminClient;

  /// Chiffres des comptes (tableau de bord).
  @GET('/api/admin/stats/accounts')
  Future<AccountStatsResponse> adminAccountStats();

  /// Recherche paginée des utilisateurs.
  @GET('/api/admin/users')
  Future<AdminUserPageResponse> adminListUsers({
    @Query('Page') int? page = 1,
    @Query('PageSize') int? pageSize = 20,
    @Query('Search') String? search,
    @Query('Role') UserRole? role,
    @Query('Status') UserStatus? status,
    @Query('Verified') bool? verified,
    @Query('GroupId') String? groupId,
  });

  /// Crée un compte Enseignant / Admin et envoie un lien d'invitation (7 jours).
  @POST('/api/admin/users')
  Future<AdminUserResponse> adminInviteUser({
    @Body() required InviteUserRequest body,
  });

  /// Renvoie un nouveau lien d'invitation (l'ancien est invalidé).
  @POST('/api/admin/users/{userId}/invitation')
  Future<void> adminResendInvitation({
    @Path('userId') required String userId,
  });

  /// Passe un étudiant délégué (ou l'inverse).
  @PUT('/api/admin/users/{userId}/role')
  Future<void> adminChangeUserRole({
    @Path('userId') required String userId,
    @Body() required ChangeRoleRequest body,
  });

  /// Valide manuellement n'importe quel étudiant.
  @POST('/api/admin/users/{userId}/verify')
  Future<AdminUserResponse> adminVerifyStudent({
    @Path('userId') required String userId,
  });

  /// Retire la vérification d'un étudiant (validation faite par erreur) ; un délégué redevient étudiant ; sessions révoquées.
  @POST('/api/admin/users/{userId}/unverify')
  Future<AdminUserResponse> adminUnverifyStudent({
    @Path('userId') required String userId,
  });

  /// Suspend un compte et révoque toutes ses sessions.
  @POST('/api/admin/users/{userId}/suspend')
  Future<void> adminSuspendUser({
    @Path('userId') required String userId,
  });

  /// Réactive un compte suspendu.
  @POST('/api/admin/users/{userId}/reactivate')
  Future<void> adminReactivateUser({
    @Path('userId') required String userId,
  });

  /// Nouvelle année universitaire : tous les étudiants doivent rechoisir leur classe.
  @POST('/api/admin/academic-year/reset-groups')
  Future<AcademicYearResetResponse> adminStartNewAcademicYear();
}
