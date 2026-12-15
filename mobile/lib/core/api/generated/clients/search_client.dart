// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/people_limit_dto.dart';
import '../models/search_query_request.dart';
import '../models/search_response.dart';
import '../models/suggest_request.dart';

part 'search_client.g.dart';

@RestApi()
abstract class SearchClient {
  factory SearchClient(Dio dio, {String? baseUrl}) = _SearchClient;

  /// Comptes ayant atteint le plafond horaire de recherches de personnes (30 derniers jours, sans les termes).
  @GET('/api/admin/search/people-limits')
  Future<List<PeopleLimitDto>> searchPeopleLimits();

  /// Suggestions pendant la frappe : 3 résultats par type, selon les droits de chaque module.
  @POST('/api/search/suggest')
  Future<SearchResponse> searchSuggest({
    @Body() required SuggestRequest body,
  });

  /// Page de résultats : « Tout » (5 par type) ou un type (20 par page), avec les nombres par type en première page.
  @POST('/api/search')
  Future<SearchResponse> search({
    @Body() required SearchQueryRequest body,
  });
}
