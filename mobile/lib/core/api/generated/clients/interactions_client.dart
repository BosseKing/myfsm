// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/comment_decision_request.dart';
import '../models/comment_queue_item.dart';
import '../models/interaction_content_report.dart';
import '../models/interaction_report_request.dart';
import '../models/interaction_thread.dart';
import '../models/new_comment_request.dart';
import '../models/threads_request.dart';

part 'interactions_client.g.dart';

@RestApi()
abstract class InteractionsClient {
  factory InteractionsClient(Dio dio, {String? baseUrl}) = _InteractionsClient;

  /// Fils de commentaires de plusieurs contenus (50 au plus) ; les contenus inaccessibles sont absents de la réponse.
  @POST('/api/interactions/threads')
  Future<List<InteractionThread>> getInteractionThreads({
    @Body() required ThreadsRequest body,
  });

  /// Commentaire ou réponse (un seul niveau). 30 par heure et par module ; 403 posting_suspended ; 429 comment_rate_limited.
  @POST('/api/interactions/comments')
  Future<InteractionThread> addInteractionComment({
    @Body() required NewCommentRequest body,
  });

  @DELETE('/api/interactions/comments/{id}')
  Future<InteractionThread> deleteInteractionComment({
    @Path('id') required String id,
  });

  /// Un signalement actif par compte ; masqué au 3e.
  @POST('/api/interactions/comments/{id}/reports')
  Future<void> reportInteractionComment({
    @Path('id') required String id,
    @Body() required InteractionReportRequest body,
  });

  /// decision : remove (motif), restore (commentaire masqué), dismiss (signalements rejetés). Modérateurs du contenu seulement.
  @POST('/api/interactions/comments/{id}/moderation/{decision}')
  Future<void> moderateInteractionComment({
    @Path('id') required String id,
    @Path('decision') required String decision,
    @Body() required CommentDecisionRequest body,
  });

  /// Commentaires masqués ou signalés que je peux modérer (scope : club, groupe… selon le module).
  @GET('/api/interactions/comments/queue')
  Future<List<CommentQueueItem>> getInteractionCommentQueue({
    @Query('module') String? module,
    @Query('scope') String? scope,
  });

  /// Signaler un contenu (publication, ressource, annonce, profil…). Masqué au 3e si le module le demande.
  @POST('/api/interactions/reports')
  Future<void> reportInteractionContent({
    @Body() required InteractionContentReport body,
  });
}
