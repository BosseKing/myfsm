// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:dio/dio.dart';
import 'package:retrofit/retrofit.dart';

import '../models/announcement_category.dart';
import '../models/feed_filter.dart';
import '../models/feed_page.dart';
import '../models/feed_seen_response.dart';
import '../models/unread_count_response.dart';

part 'feed_client.g.dart';

@RestApi()
abstract class FeedClient {
  factory FeedClient(Dio dio, {String? baseUrl}) = _FeedClient;

  /// Fil : annonces qui me concernent et ressources de mon niveau, par date. Pagination par curseur.
  @GET('/api/feed')
  Future<FeedPage> getFeed({
    @Query('type') FeedFilter? type,
    @Query('category') AnnouncementCategory? category,
    @Query('cursor') DateTime? cursor,
    @Query('since') DateTime? since,
  });

  @GET('/api/feed/unread-count')
  Future<UnreadCountResponse> getFeedUnreadCount();

  /// Enregistre ma visite du fil (remet le compteur à zéro).
  @POST('/api/feed/seen')
  Future<FeedSeenResponse> markFeedSeen();
}
