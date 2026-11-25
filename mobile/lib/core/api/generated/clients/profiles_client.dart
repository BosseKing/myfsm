// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/person_card.dart';
import '../models/privacy_request.dart';
import '../models/profile_posts_page.dart';
import '../models/profile_request.dart';
import '../models/profile_resources.dart';
import '../models/profile_view.dart';

part 'profiles_client.g.dart';

@RestApi()
abstract class ProfilesClient {
  factory ProfilesClient(Dio dio, {String? baseUrl}) = _ProfilesClient;

  /// Profil public : relation, « Se connecter » possible ou non, connexions (selon le réglage), en commun, clubs, compteurs. 404 si bloqué ou suspendu.
  @GET('/api/profiles/{handle}')
  Future<ProfileView> getProfile({
    @Path('handle') required String handle,
  });

  @GET('/api/profiles/{handle}/posts')
  Future<ProfilePostsPage> getProfilePosts({
    @Path('handle') required String handle,
    @Query('cursor') DateTime? cursor,
  });

  /// Ressources partagées sous son nom (jamais les dépôts anonymes).
  @GET('/api/profiles/{handle}/resources')
  Future<ProfileResources> getProfileResources({
    @Path('handle') required String handle,
  });

  /// Connexions du profil, selon son réglage (403 connections_hidden).
  @GET('/api/profiles/{handle}/connections')
  Future<List<PersonCard>> getProfileConnections({
    @Path('handle') required String handle,
  });

  @GET('/api/me/profile')
  Future<ProfileView> getMyProfile();

  /// Bio (300), compétences (15 au plus), liens https (LinkedIn et GitHub sur leur domaine).
  @PUT('/api/me/profile')
  Future<ProfileView> updateMyProfile({
    @Body() required ProfileRequest body,
  });

  /// Qui peut m'envoyer une demande ; qui voit mes connexions. Appliqué aussitôt.
  @PUT('/api/me/profile/privacy')
  Future<ProfileView> setMyPrivacy({
    @Body() required PrivacyRequest body,
  });

  /// Photo déjà recadrée en carré (JPG, PNG) : WebP 96 et 400 px, sans EXIF.
  @MultiPart()
  @POST('/api/me/profile/avatar')
  Future<ProfileView> setMyAvatar();

  @DELETE('/api/me/profile/avatar')
  Future<ProfileView> removeMyAvatar();

  /// Bannière déjà recadrée au format 3:1 : WebP 600×200 et 1 500×500.
  @MultiPart()
  @POST('/api/me/profile/banner')
  Future<ProfileView> setMyBanner();

  @DELETE('/api/me/profile/banner')
  Future<ProfileView> removeMyBanner();
}
