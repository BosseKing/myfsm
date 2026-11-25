import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/logo.dart';
import 'publish_sheet.dart';

/// Nombre de notifications non lues, rafraîchi toutes les 2 minutes (comme le web).
final unreadNotificationsProvider = FutureProvider.autoDispose<int>((ref) async {
  final timer = Timer(const Duration(minutes: 2), ref.invalidateSelf);
  ref.onDispose(timer.cancel);
  final r = await guard(ref.read(apiProvider).notifications.unreadNotifications());
  return r.count;
});

/// En-tête des onglets principaux : logo, recherche, notifications, avatar (comme le site sur téléphone).
class MainAppBar extends ConsumerWidget implements PreferredSizeWidget {
  const MainAppBar({super.key, this.title});
  final String? title;

  @override
  Size get preferredSize => const Size.fromHeight(kToolbarHeight);

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final unread = ref.watch(unreadNotificationsProvider).value ?? 0;
    final t = context.tokens;
    return AppBar(
      titleSpacing: Space.s4,
      title: title == null ? const FsmLogo(size: 32) : Text(title!),
      actions: [
        IconButton(tooltip: 'Rechercher', onPressed: () => context.push('/recherche'), icon: const Icon(Icons.search)),
        IconButton.filled(tooltip: 'Publier', onPressed: () => showPublishSheet(context), icon: const Icon(Icons.add)),
        IconButton(
          tooltip: 'Notifications',
          onPressed: () => context.push('/notifications'),
          icon: Badge(
            isLabelVisible: unread > 0,
            backgroundColor: t.danger,
            label: Text(unread > 99 ? '99+' : '$unread'),
            child: const Icon(Icons.notifications_none),
          ),
        ),
        Padding(
          padding: const EdgeInsets.only(right: Space.s3, left: Space.s1),
          child: InkWell(
            customBorder: const CircleBorder(),
            onTap: () => context.push('/moi'),
            child: PersonAvatar(name: user.fullName, size: 34),
          ),
        ),
      ],
    );
  }
}
