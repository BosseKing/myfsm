// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/closure_dto.dart';
import '../models/closure_request.dart';
import '../models/my_timetable_response.dart';
import '../models/set_week_parity_request.dart';
import '../models/timetable_admin_status_response.dart';

part 'timetable_client.g.dart';

@RestApi()
abstract class TimetableClient {
  factory TimetableClient(Dio dio, {String? baseUrl}) = _TimetableClient;

  /// Emploi du temps de ma classe pour une semaine (week = une date de la semaine, défaut : aujourd'hui). status : available, not_synced, no_group, not_applicable (enseignant, admin), out_of_period, no_sessions.
  @GET('/api/timetable/me')
  Future<MyTimetableResponse> getMyTimetable({
    @Query('week') DateTime? week,
  });

  /// Emploi du temps en vigueur et dernier import bloqué par le garde-fou (séances avant / après).
  @GET('/api/admin/timetable/status')
  Future<TimetableAdminStatusResponse> getTimetableStatus();

  /// Inverse (ou non) l'alternance des semaines A / B de l'emploi du temps en vigueur.
  @POST('/api/admin/timetable/week-parity')
  Future<TimetableAdminStatusResponse> setTimetableWeekParity({
    @Body() required SetWeekParityRequest body,
  });

  /// Applique de force un import bloqué par le garde-fou.
  @POST('/api/admin/timetable/versions/{versionId}/apply')
  Future<TimetableAdminStatusResponse> forceApplyTimetable({
    @Path('versionId') required String versionId,
  });

  /// Jours ou périodes sans cours (vacances, examens).
  @GET('/api/admin/timetable/closures')
  Future<List<ClosureDto>> listClosures();

  /// Ajouter une période sans cours (bornes incluses).
  @POST('/api/admin/timetable/closures')
  Future<ClosureDto> addClosure({
    @Body() required ClosureRequest body,
  });

  @DELETE('/api/admin/timetable/closures/{id}')
  Future<void> deleteClosure({
    @Path('id') required String id,
  });
}
