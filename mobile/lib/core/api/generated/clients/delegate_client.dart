// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/classmate_response.dart';

part 'delegate_client.g.dart';

@RestApi()
abstract class DelegateClient {
  factory DelegateClient(Dio dio, {String? baseUrl}) = _DelegateClient;

  /// Étudiants de la classe du délégué (filtrée côté serveur, quels que soient les paramètres).
  @GET('/api/delegate/students')
  Future<List<ClassmateResponse>> listClassmates({
    @Query('verified') bool? verified,
  });

  /// Valide manuellement un étudiant de SA classe (404 sinon).
  @POST('/api/delegate/students/{studentId}/verify')
  Future<ClassmateResponse> verifyClassmate({
    @Path('studentId') required String studentId,
  });
}
