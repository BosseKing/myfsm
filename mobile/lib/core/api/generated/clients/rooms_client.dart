// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/admin_room_dto.dart';
import '../models/room_detail_response.dart';
import '../models/room_filters_response.dart';
import '../models/room_now_dto.dart';
import '../models/room_type.dart';
import '../models/rooms_now_response.dart';
import '../models/rooms_search_response.dart';
import '../models/update_room_request.dart';

part 'rooms_client.g.dart';

@RestApi()
abstract class RoomsClient {
  factory RoomsClient(Dio dio, {String? baseUrl}) = _RoomsClient;

  /// Salles libres en ce moment (heure de la faculté), triées par durée de disponibilité, favoris à part.
  @GET('/api/rooms/now')
  Future<RoomsNowResponse> getRoomsNow();

  /// Salles libres un jour donné pendant tous les créneaux de from à to (inclus).
  @GET('/api/rooms/search')
  Future<RoomsSearchResponse> searchRooms({
    @Query('date') required DateTime date,
    @Query('from') required int from,
    @Query('to') int? to,
    @Query('building') String? building,
    @Query('type') RoomType? type,
    @Query('minCapacity') int? minCapacity,
  });

  /// Bâtiments, types, créneaux, dates de validité et catalogue des salles.
  @GET('/api/rooms/filters')
  Future<RoomFiltersResponse> getRoomFilters();

  /// Salle : occupation de la semaine (week = une date de la semaine) et état actuel.
  @GET('/api/rooms/{key}')
  Future<RoomDetailResponse> getRoom({
    @Path('key') required String key,
    @Query('week') DateTime? week,
  });

  /// Épingler une salle (20 au plus).
  @PUT('/api/rooms/{key}/favorite')
  Future<void> addFavoriteRoom({
    @Path('key') required String key,
  });

  @DELETE('/api/rooms/{key}/favorite')
  Future<void> removeFavoriteRoom({
    @Path('key') required String key,
  });

  /// « En fait occupée » pour le créneau en cours (comptes vérifiés ; 10 par jour).
  @POST('/api/rooms/{key}/report')
  Future<RoomNowDto> reportRoomBusy({
    @Path('key') required String key,
  });

  @DELETE('/api/rooms/{key}/report')
  Future<void> cancelRoomReport({
    @Path('key') required String key,
  });

  /// Fiches des salles : valeurs déduites et corrections.
  @GET('/api/admin/rooms')
  Future<List<AdminRoomDto>> adminListRooms();

  /// Corriger bâtiment, type, étage, capacité, masquage (jamais écrasés par la synchro).
  @PUT('/api/admin/rooms/{key}')
  Future<void> adminUpdateRoom({
    @Path('key') required String key,
    @Body() required UpdateRoomRequest body,
  });

  /// Revenir au bâtiment, type et étage déduits du nom.
  @POST('/api/admin/rooms/{key}/reset')
  Future<void> adminResetRoom({
    @Path('key') required String key,
  });
}
