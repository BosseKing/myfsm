// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/like_state.dart';
import '../models/moderation_decision.dart';
import '../models/network_comments_enabled_request.dart';
import '../models/network_moderation_log_dto.dart';
import '../models/network_post.dart';
import '../models/network_post_request.dart';
import '../models/network_report_target.dart';
import '../models/network_reported_item.dart';
import '../models/person_card.dart';
import '../models/posting_suspension_dto.dart';
import '../models/posting_suspension_request.dart';
import '../models/uploaded_image.dart';

part 'network_client.g.dart';

@RestApi()
abstract class NetworkClient {
  factory NetworkClient(Dio dio, {String? baseUrl}) = _NetworkClient;

  /// Pose le cookie média (24 h, HttpOnly, limité à /media) : photos et images servies sans lien signé, en cache navigateur.
  @POST('/api/media/session')
  Future<void> openMediaSession();

  /// Image d'une publication (JPG, PNG) : WebP 640 et 1 280 px, sans EXIF.
  @MultiPart()
  @POST('/api/network/posts/images')
  Future<UploadedImage> uploadNetworkImage();

  /// 429 : 10 publications par heure ; 3 par jour pour un compte vérifié depuis moins de 24 h. 403 posting_suspended.
  @POST('/api/network/posts')
  Future<NetworkPost> createNetworkPost({
    @Body() required NetworkPostRequest body,
  });

  @GET('/api/network/posts/{id}')
  Future<NetworkPost> getNetworkPost({
    @Path('id') required String id,
  });

  /// Modifier (mention « modifiée »).
  @PUT('/api/network/posts/{id}')
  Future<NetworkPost> updateNetworkPost({
    @Path('id') required String id,
    @Body() required NetworkPostRequest body,
  });

  @DELETE('/api/network/posts/{id}')
  Future<void> deleteNetworkPost({
    @Path('id') required String id,
  });

  @PUT('/api/network/posts/{id}/comments-enabled')
  Future<NetworkPost> setNetworkPostComments({
    @Path('id') required String id,
    @Body() required NetworkCommentsEnabledRequest body,
  });

  @PUT('/api/network/posts/{id}/like')
  Future<LikeState> likeNetworkPost({
    @Path('id') required String id,
  });

  @DELETE('/api/network/posts/{id}/like')
  Future<LikeState> unlikeNetworkPost({
    @Path('id') required String id,
  });

  @GET('/api/network/posts/{id}/likes')
  Future<List<PersonCard>> listNetworkPostLikes({
    @Path('id') required String id,
  });

  /// Publications, profils, photos et bannières signalés (les commentaires : file du moteur d'interactions).
  @GET('/api/moderation/network')
  Future<List<NetworkReportedItem>> networkModerationQueue();

  @GET('/api/moderation/network/log')
  Future<List<NetworkModerationLogDto>> networkModerationLog();

  /// Retirer (photo ou bannière supprimée ; profil : bio, compétences et liens effacés). Tracé.
  @POST('/api/moderation/network/{type}/{id}/remove')
  Future<void> networkModerationRemove({
    @Path('type') required NetworkReportTarget type,
    @Path('id') required String id,
    @Body() required ModerationDecision body,
  });

  /// Remettre un contenu masqué, ou classer les signalements sans suite. Tracé.
  @POST('/api/moderation/network/{type}/{id}/restore')
  Future<void> networkModerationRestore({
    @Path('type') required NetworkReportTarget type,
    @Path('id') required String id,
    @Body() required ModerationDecision body,
  });

  @GET('/api/admin/network/suspensions')
  Future<List<PostingSuspensionDto>> listPostingSuspensions();

  /// Suspendre la publication jusqu'à une date (lecture conservée), avec motif. Tracé.
  @POST('/api/admin/users/{userId}/posting-suspension')
  Future<PostingSuspensionDto> suspendPosting({
    @Path('userId') required String userId,
    @Body() required PostingSuspensionRequest body,
  });

  @DELETE('/api/admin/users/{userId}/posting-suspension')
  Future<void> liftPostingSuspension({
    @Path('userId') required String userId,
  });
}
