// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/connection_dto.dart';
import '../models/network_summary.dart';
import '../models/person_card.dart';
import '../models/request_direction.dart';
import '../models/request_dto.dart';
import '../models/send_request.dart';
import '../models/send_result.dart';
import '../models/suggestion_dto.dart';

part 'connections_client.g.dart';

@RestApi()
abstract class ConnectionsClient {
  factory ConnectionsClient(Dio dio, {String? baseUrl}) = _ConnectionsClient;

  @GET('/api/connections')
  Future<List<ConnectionDto>> listConnections({
    @Query('q') String? q,
  });

  /// Invitations reçues en attente et nombre de connexions (onglet Réseau).
  @GET('/api/connections/summary')
  Future<NetworkSummary> getNetworkSummary();

  @DELETE('/api/connections/{userId}')
  Future<void> removeConnection({
    @Path('userId') required String userId,
  });

  /// Même classe, même niveau, mêmes clubs, connexions en commun ; jamais un compte bloqué ou caché des recherches.
  @GET('/api/connections/suggestions')
  Future<List<SuggestionDto>> connectionSuggestions();

  @GET('/api/connections/requests')
  Future<List<RequestDto>> listConnectionRequests({
    @Query('direction') RequestDirection? direction,
  });

  /// Demande avec petit mot (200). Demande croisée : connexion directe. 429 : 50 par jour, 300 en attente, 30 jours après un refus.
  @POST('/api/connections/requests')
  Future<SendResult> sendConnectionRequest({
    @Body() required SendRequest body,
  });

  @POST('/api/connections/requests/{id}/accept')
  Future<void> acceptConnectionRequest({
    @Path('id') required String id,
  });

  /// Refuser : nouvelle demande de cette personne possible après 30 jours.
  @POST('/api/connections/requests/{id}/decline')
  Future<void> declineConnectionRequest({
    @Path('id') required String id,
  });

  /// Ignorer : disparaît de mes invitations, l'expéditeur n'est pas prévenu.
  @POST('/api/connections/requests/{id}/ignore')
  Future<void> ignoreConnectionRequest({
    @Path('id') required String id,
  });

  @DELETE('/api/connections/requests/{id}')
  Future<void> withdrawConnectionRequest({
    @Path('id') required String id,
  });

  @GET('/api/blocks')
  Future<List<PersonCard>> listBlocks();

  /// Masque le profil, les publications et les commentaires dans les deux sens ; supprime la connexion.
  @PUT('/api/blocks/{userId}')
  Future<void> blockUser({
    @Path('userId') required String userId,
  });

  @DELETE('/api/blocks/{userId}')
  Future<void> unblockUser({
    @Path('userId') required String userId,
  });
}
