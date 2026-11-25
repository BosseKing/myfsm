// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/auth_response.dart';
import '../models/change_group_request.dart';
import '../models/search_visibility_request.dart';

part 'me_client.g.dart';

@RestApi()
abstract class MeClient {
  factory MeClient(Dio dio, {String? baseUrl}) = _MeClient;

  /// Change de classe (libre 24 h après l'inscription, puis 1 fois / 30 jours). Renvoie de nouveaux tokens.
  @PUT('/api/me/group')
  Future<AuthResponse> changeMyGroup({
    @Body() required ChangeGroupRequest body,
  });

  /// « Ne pas apparaître dans les recherches » (invitations dans les groupes).
  @PUT('/api/me/search-visibility')
  Future<void> setSearchVisibility({
    @Body() required SearchVisibilityRequest body,
  });
}
