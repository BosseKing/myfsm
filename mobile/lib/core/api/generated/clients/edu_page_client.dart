// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/group_import_result.dart';

part 'edu_page_client.g.dart';

@RestApi()
abstract class EduPageClient {
  factory EduPageClient(Dio dio, {String? baseUrl}) = _EduPageClient;

  /// Récupère tout de suite les classes sur EduPage et les synchronise (1 essai). 409 si le garde-fou bloque ou si une synchronisation est en cours, 502 si EduPage est injoignable.
  @POST('/api/admin/edupage/sync')
  Future<GroupImportResult> syncGroupsFromEduPage();
}
