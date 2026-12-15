import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';

/// État du fil pour un filtre : épinglées, éléments chargés, curseur de la page suivante.
class FeedState {
  const FeedState({this.pinned = const [], this.items = const [], this.cursor, this.since, this.hasClass = true, this.loadingMore = false, this.moreError});
  final List<AnnouncementSummary> pinned;
  final List<FeedItem> items;
  final DateTime? cursor;
  final DateTime? since;
  final bool hasClass;
  final bool loadingMore;
  final Object? moreError;

  bool get hasMore => cursor != null;

  FeedState copyWith({List<FeedItem>? items, DateTime? cursor, bool clearCursor = false, bool? loadingMore, Object? moreError}) => FeedState(
        pinned: pinned,
        items: items ?? this.items,
        cursor: clearCursor ? null : (cursor ?? this.cursor),
        since: since,
        hasClass: hasClass,
        loadingMore: loadingMore ?? this.loadingMore,
        moreError: moreError,
      );
}

/// Fil paginé par curseur. La date de la visite précédente (« since ») vient de la première page et est
/// repassée aux pages suivantes, pour que « Nouveau » reste cohérent.
class FeedController extends AsyncNotifier<FeedState> {
  FeedController(this.filter);
  final FeedFilter filter;

  FsmApi get _api => ref.read(apiProvider);

  @override
  Future<FeedState> build() async {
    final page = await guard(_api.feed.getFeed(type: filter));
    // Visite du fil enregistrée : le compteur de nouveautés repart de zéro (sans bloquer l'affichage).
    if (filter == FeedFilter.tout) guard(_api.feed.markFeedSeen()).ignore();
    return FeedState(pinned: page.pinned, items: page.items, cursor: page.nextCursor, since: page.since, hasClass: page.hasClass);
  }

  Future<void> loadMore() async {
    final current = state.value;
    if (current == null || !current.hasMore || current.loadingMore) return;
    state = AsyncData(current.copyWith(loadingMore: true));
    try {
      final page = await guard(_api.feed.getFeed(type: filter, cursor: current.cursor, since: current.since));
      state = AsyncData(current.copyWith(items: [...current.items, ...page.items], cursor: page.nextCursor, clearCursor: page.nextCursor == null, loadingMore: false));
    } catch (e) {
      state = AsyncData(current.copyWith(loadingMore: false, moreError: e));
    }
  }
}

final feedProvider = AsyncNotifierProvider.autoDispose.family<FeedController, FeedState, FeedFilter>(FeedController.new);
