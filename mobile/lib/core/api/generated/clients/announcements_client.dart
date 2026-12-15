// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/admin_announcement_page.dart';
import '../models/announcement_category.dart';
import '../models/announcement_detail.dart';
import '../models/announcement_request.dart';
import '../models/announcement_stats_response.dart';
import '../models/announcement_status.dart';
import '../models/announcement_summary.dart';
import '../models/attachment_url_response.dart';
import '../models/comments_enabled_request.dart';
import '../models/content_moderation_request.dart';
import '../models/moderation_log_dto.dart';
import '../models/publish_options.dart';
import '../models/revision_dto.dart';
import '../models/uploaded_attachment_response.dart';

part 'announcements_client.g.dart';

@RestApi()
abstract class AnnouncementsClient {
  factory AnnouncementsClient(Dio dio, {String? baseUrl}) = _AnnouncementsClient;

  /// Ce que je peux publier : enseignant et admin (toutes les cibles), délégué (cibles qui contiennent sa classe).
  @GET('/api/announcements/options')
  Future<PublishOptions> getPublishOptions();

  @GET('/api/announcements/mine')
  Future<List<AnnouncementSummary>> getMyAnnouncements();

  /// Annonces expirées qui me concernent (sorties du fil, toujours consultables).
  @GET('/api/announcements/expired')
  Future<List<AnnouncementSummary>> getExpiredAnnouncements();

  /// Pièce jointe (multipart, champ « file ») : PDF, JPG, PNG, DOCX, PPTX ≤ 20 Mo. Images compressées, sans EXIF.
  @MultiPart()
  @POST('/api/announcements/files')
  Future<UploadedAttachmentResponse> uploadAnnouncementFile();

  /// Publier. 403 target_not_allowed hors de ses droits ; 409 pin_limit si un délégué a déjà une annonce épinglée.
  @POST('/api/announcements')
  Future<AnnouncementDetail> createAnnouncement({
    @Body() required AnnouncementRequest body,
  });

  @GET('/api/announcements/{id}')
  Future<AnnouncementDetail> getAnnouncement({
    @Path('id') required String id,
  });

  /// Modifier (auteur). La version précédente est gardée dans l'historique.
  @PUT('/api/announcements/{id}')
  Future<AnnouncementDetail> updateAnnouncement({
    @Path('id') required String id,
    @Body() required AnnouncementRequest body,
  });

  @DELETE('/api/announcements/{id}')
  Future<void> deleteAnnouncement({
    @Path('id') required String id,
  });

  @PUT('/api/announcements/{id}/comments-enabled')
  Future<AnnouncementDetail> setAnnouncementCommentsEnabled({
    @Path('id') required String id,
    @Body() required CommentsEnabledRequest body,
  });

  /// Versions précédentes (la plus récente d'abord).
  @GET('/api/announcements/{id}/revisions')
  Future<List<RevisionDto>> getAnnouncementRevisions({
    @Path('id') required String id,
  });

  @GET('/api/announcements/{id}/files/{fileId}/preview')
  Future<AttachmentUrlResponse> getAnnouncementFilePreviewUrl({
    @Path('id') required String id,
    @Path('fileId') required String fileId,
  });

  @POST('/api/announcements/{id}/files/{fileId}/download')
  Future<AttachmentUrlResponse> getAnnouncementFileDownloadUrl({
    @Path('id') required String id,
    @Path('fileId') required String fileId,
  });

  /// Retirer (admin, motif et explication obligatoires, trace).
  @POST('/api/announcements/{id}/moderation/remove')
  Future<AnnouncementDetail> removeAnnouncement({
    @Path('id') required String id,
    @Body() required ContentModerationRequest body,
  });

  /// Classer les signalements sans suite (admin) : l'annonce reste en ligne.
  @POST('/api/announcements/{id}/moderation/dismiss')
  Future<AnnouncementDetail> dismissAnnouncementReports({
    @Path('id') required String id,
    @Body() required ContentModerationRequest body,
  });

  @GET('/api/announcements/{id}/moderation/history')
  Future<List<ModerationLogDto>> getAnnouncementModerationHistory({
    @Path('id') required String id,
  });

  /// Chiffres des annonces et des commentaires (tableau de bord).
  @GET('/api/admin/stats/announcements')
  Future<AnnouncementStatsResponse> adminAnnouncementStats();

  /// Toutes les annonces (admin), avec filtres : statut, catégorie, expirées, recherche (titre, auteur).
  @GET('/api/admin/announcements')
  Future<AdminAnnouncementPage> adminListAnnouncements({
    @Query('status') AnnouncementStatus? status,
    @Query('category') AnnouncementCategory? category,
    @Query('expired') bool? expired,
    @Query('q') String? q,
    @Query('page') int? page,
  });
}
