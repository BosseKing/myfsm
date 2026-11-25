// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/group_import_result.dart';
import '../models/group_sync_request.dart';
import '../models/group_sync_status_response.dart';
import '../models/group_tree_response.dart';

part 'groups_client.g.dart';

@RestApi()
abstract class GroupsClient {
  factory GroupsClient(Dio dio, {String? baseUrl}) = _GroupsClient;

  /// Classes actives en cascade filière → niveau → TD → TP.
  @GET('/api/groups/tree')
  Future<GroupTreeResponse> getGroupTree();

  /// Importe manuellement la liste complète des classes (admin ou clé d'API X-Api-Key). 409 si le garde-fou bloque.
  @POST('/api/admin/groups/sync')
  Future<GroupImportResult> syncGroups({
    @Body() required GroupSyncRequest body,
  });

  /// Date et résultat de la dernière synchronisation des classes (et de la dernière réussie).
  @GET('/api/admin/groups/sync-status')
  Future<GroupSyncStatusResponse> getGroupSyncStatus();

  /// Historique des synchronisations des classes (les plus récentes d'abord).
  @GET('/api/admin/groups/sync-runs')
  Future<List<GroupImportResult>> listGroupSyncRuns({
    @Query('limit') int? limit,
  });
}
