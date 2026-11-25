// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/create_resource_request.dart';
import '../models/file_url_response.dart';
import '../models/moderation_entry_dto.dart';
import '../models/moderation_item.dart';
import '../models/moderation_request.dart';
import '../models/quota_response.dart';
import '../models/resource_catalog_response.dart';
import '../models/resource_detail.dart';
import '../models/resource_list_item.dart';
import '../models/resource_page.dart';
import '../models/resource_stats_response.dart';
import '../models/resource_type.dart';
import '../models/update_resource_request.dart';
import '../models/uploaded_file_response.dart';

part 'resources_client.g.dart';

@RestApi()
abstract class ResourcesClient {
  factory ResourcesClient(Dio dio, {String? baseUrl}) = _ResourcesClient;

  /// Chiffres des ressources (tableau de bord) : en ligne, signalées, par filière, les plus téléchargées.
  @GET('/api/admin/stats/resources')
  Future<ResourceStatsResponse> adminResourceStats();

  /// Matières d'une filière et d'un niveau (par défaut ceux de ma classe), avec le nombre de ressources.
  @GET('/api/resources/catalog')
  Future<ResourceCatalogResponse> getResourceCatalog({
    @Query('program') String? program,
    @Query('level') int? level,
  });

  /// Liste ou recherche plein texte (titre, description, matière). sort : recent (défaut) ou downloads.
  @GET('/api/resources')
  Future<ResourcePage> searchResources({
    @Query('program') String? program,
    @Query('level') int? level,
    @Query('subject') String? subject,
    @Query('type') ResourceType? type,
    @Query('q') String? q,
    @Query('sort') String? sort,
    @Query('page') int? page,
  });

  /// Étape 2 du dépôt : publie la ressource. 409 duplicate_resource si le fichier est déjà dans cette matière.
  @POST('/api/resources')
  Future<ResourceDetail> createResource({
    @Body() required CreateResourceRequest body,
  });

  /// Mes dépôts (visibles, masqués ou retirés).
  @GET('/api/resources/mine')
  Future<List<ResourceListItem>> getMyResources();

  /// Dépôts du jour / limite (20 par jour).
  @GET('/api/resources/quota')
  Future<QuotaResponse> getResourceQuota();

  /// Ressources masquées ou signalées : délégué (sa filière et son niveau) ou admin (tout).
  @GET('/api/resources/moderation')
  Future<List<ModerationItem>> getModerationQueue();

  @GET('/api/resources/{id}')
  Future<ResourceDetail> getResource({
    @Path('id') required String id,
  });

  @PUT('/api/resources/{id}')
  Future<ResourceDetail> updateResource({
    @Path('id') required String id,
    @Body() required UpdateResourceRequest body,
  });

  @DELETE('/api/resources/{id}')
  Future<void> deleteResource({
    @Path('id') required String id,
  });

  /// URL signée (5 min) pour l'aperçu d'un PDF ou d'une image. 429 au-delà de 100 demandes par heure.
  @GET('/api/resources/{id}/preview')
  Future<FileUrlResponse> getResourcePreviewUrl({
    @Path('id') required String id,
  });

  /// URL signée (5 min) de téléchargement ; compte le téléchargement. 429 au-delà de 100 demandes par heure.
  @POST('/api/resources/{id}/download')
  Future<FileUrlResponse> getResourceDownloadUrl({
    @Path('id') required String id,
  });

  /// Étape 1 du dépôt (multipart, champ « files ») : un fichier (PDF, JPG, PNG, DOCX, PPTX ≤ 20 Mo) ou jusqu'à 20 photos assemblées en un PDF. Renvoie les ressources déjà publiées avec le même fichier.
  @MultiPart()
  @POST('/api/resources/files')
  Future<UploadedFileResponse> uploadResourceFile();

  /// Retirer (motif et explication). Motif ContenuProtege : le fichier ne pourra plus être redéposé.
  @POST('/api/resources/{id}/moderation/remove')
  Future<ResourceDetail> removeResource({
    @Path('id') required String id,
    @Body() required ModerationRequest body,
  });

  /// Remettre en ligne une ressource masquée ou signalée (les signalements sont effacés).
  @POST('/api/resources/{id}/moderation/restore')
  Future<ResourceDetail> restoreResource({
    @Path('id') required String id,
    @Body() required ModerationRequest body,
  });

  @GET('/api/resources/{id}/moderation/history')
  Future<List<ModerationEntryDto>> getResourceModerationHistory({
    @Path('id') required String id,
  });
}
