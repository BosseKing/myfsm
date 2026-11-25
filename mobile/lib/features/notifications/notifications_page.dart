import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import '../home/feed_cards.dart' show IconAvatar;
import '../shell/app_bar.dart' show unreadNotificationsProvider;

class _NotificationsState {
  const _NotificationsState(this.items, this.cursor, {this.loadingMore = false});
  final List<NotificationDto> items;
  final DateTime? cursor;
  final bool loadingMore;
}

class _NotificationsController extends AsyncNotifier<_NotificationsState> {
  FsmApi get _api => ref.read(apiProvider);

  @override
  Future<_NotificationsState> build() async {
    final page = await guard(_api.notifications.listNotifications());
    return _NotificationsState(page.items, page.nextCursor);
  }

  Future<void> loadMore() async {
    final s = state.value;
    if (s == null || s.cursor == null || s.loadingMore) return;
    state = AsyncData(_NotificationsState(s.items, s.cursor, loadingMore: true));
    try {
      final page = await guard(_api.notifications.listNotifications(cursor: s.cursor));
      state = AsyncData(_NotificationsState([...s.items, ...page.items], page.nextCursor));
    } catch (_) {
      state = AsyncData(_NotificationsState(s.items, s.cursor));
    }
  }

  void _replace(List<NotificationDto> items) {
    final s = state.value;
    if (s != null) state = AsyncData(_NotificationsState(items, s.cursor));
  }

  Future<void> remove(NotificationDto n) async {
    final s = state.value;
    if (s == null) return;
    _replace([for (final x in s.items) if (x.id != n.id) x]);
    await guard(_api.notifications.deleteNotification(id: n.id));
    ref.invalidate(unreadNotificationsProvider);
  }

  Future<void> readAll() async {
    await guard(_api.notifications.readAllNotifications());
    ref.invalidateSelf();
    ref.invalidate(unreadNotificationsProvider);
  }

  /// Marque comme lue et renvoie le lien à ouvrir (null : contenu devenu indisponible).
  Future<String?> open(NotificationDto n) async {
    final r = await guard(_api.notifications.openNotification(id: n.id));
    ref.invalidateSelf();
    ref.invalidate(unreadNotificationsProvider);
    return r.unavailable ? null : r.url;
  }
}

final _notificationsProvider = AsyncNotifierProvider.autoDispose<_NotificationsController, _NotificationsState>(_NotificationsController.new);

IconData _categoryIcon(NotificationCategory c) => switch (c) {
      NotificationCategory.demandesConnexion => Icons.person_add_alt,
      NotificationCategory.activiteReseau => Icons.thumb_up_alt_outlined,
      NotificationCategory.commentaires => Icons.chat_bubble_outline,
      NotificationCategory.invitations => Icons.mail_outline,
      NotificationCategory.clubsGroupes => Icons.groups_outlined,
      NotificationCategory.annonces || NotificationCategory.annoncesImportantes => Icons.campaign_outlined,
      NotificationCategory.rappels => Icons.alarm,
      NotificationCategory.moderation => Icons.shield_outlined,
      _ => Icons.notifications_none,
    };

class NotificationsPage extends ConsumerWidget {
  const NotificationsPage({super.key});

  Future<void> _open(BuildContext context, WidgetRef ref, NotificationDto n) async {
    try {
      final url = await ref.read(_notificationsProvider.notifier).open(n);
      if (!context.mounted) return;
      if (url == null) {
        showToast(context, "Ce contenu n'est plus disponible.");
      } else {
        context.push(url.split('#').first);
      }
    } catch (e) {
      if (context.mounted) showToast(context, 'Ouverture impossible. Réessayez.');
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final state = ref.watch(_notificationsProvider);
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(
        title: const Text('Notifications'),
        actions: [
          TextButton(onPressed: () => ref.read(_notificationsProvider.notifier).readAll(), child: const Text('Tout marquer comme lu')),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(_notificationsProvider.future),
        child: state.when(
          loading: () => ListView(children: [for (var i = 0; i < 6; i++) const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 44))]),
          error: (e, _) => ListView(padding: const EdgeInsets.all(Space.s4), children: [ErrorBox(e, onRetry: () => ref.invalidate(_notificationsProvider))]),
          data: (s) => s.items.isEmpty
              ? ListView(children: const [
                  EmptyState(icon: Icons.notifications_none, title: 'Aucune notification', text: 'Les demandes de connexion, commentaires et annonces apparaîtront ici.'),
                ])
              : NotificationListener<ScrollNotification>(
                  onNotification: (n) {
                    if (n.metrics.extentAfter < 400) ref.read(_notificationsProvider.notifier).loadMore();
                    return false;
                  },
                  child: ListView.separated(
                    itemCount: s.items.length + 1,
                    separatorBuilder: (_, _) => Divider(height: 1, color: t.border),
                    itemBuilder: (context, i) {
                      if (i == s.items.length) {
                        return Padding(
                          padding: const EdgeInsets.all(Space.s5),
                          child: Center(child: s.loadingMore ? const CircularProgressIndicator() : const SizedBox.shrink()),
                        );
                      }
                      final n = s.items[i];
                      return Dismissible(
                        key: ValueKey(n.id),
                        direction: DismissDirection.endToStart,
                        background: Container(
                          color: t.dangerSoft,
                          alignment: Alignment.centerRight,
                          padding: const EdgeInsets.only(right: Space.s5),
                          child: Icon(Icons.delete_outline, color: t.danger),
                        ),
                        onDismissed: (_) => ref.read(_notificationsProvider.notifier).remove(n),
                        child: _NotificationRow(n: n, onTap: () => _open(context, ref, n)),
                      );
                    },
                  ),
                ),
        ),
      ),
    );
  }
}

class _NotificationRow extends StatelessWidget {
  const _NotificationRow({required this.n, required this.onTap});
  final NotificationDto n;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Material(
      color: n.read ? t.surface : t.accentSubtle,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s3),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              n.actor != null && !n.unavailable
                  ? PersonAvatar(name: n.actor!.name, url: n.actor!.avatarUrl, size: 44)
                  : IconAvatar(n.unavailable ? Icons.error_outline : _categoryIcon(n.category), size: 44),
              const SizedBox(width: Space.s3),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(n.text, style: TextStyle(color: n.unavailable ? t.textSecondary : t.text, height: 1.4)),
                    const SizedBox(height: 2),
                    Text(formatRelative(n.updatedAt), style: Theme.of(context).textTheme.bodySmall),
                  ],
                ),
              ),
              if (!n.read) Padding(padding: const EdgeInsets.only(top: 6, left: Space.s2), child: CircleAvatar(radius: 5, backgroundColor: t.accent)),
            ],
          ),
        ),
      ),
    );
  }
}
