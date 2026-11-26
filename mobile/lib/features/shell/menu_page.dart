import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../classroom/classroom_pages.dart' show classroomEnabledProvider;
import '../rooms/rooms_pages.dart' show roomsEnabledProvider;
import '../announcements/compose_page.dart' show publishOptionsProvider;
import '../moderation/moderation_page.dart' show isModerator;
import 'app_bar.dart';

/// Onglet « Menu » : les pages qui n'ont pas d'onglet (comme la feuille « Menu » du site sur téléphone).
class MenuPage extends ConsumerWidget {
  const MenuPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final rooms = ref.watch(roomsEnabledProvider).value ?? false;
    final courses = ref.watch(classroomEnabledProvider).value ?? false;
    final announce = ref.watch(publishOptionsProvider).value?.canPublish ?? false;
    final t = context.tokens;
    Widget item(IconData icon, String label, String path) => ListTile(
          leading: Icon(icon, color: t.textSecondary),
          title: Text(label, style: const TextStyle(fontWeight: FontWeight.w600)),
          trailing: Icon(Icons.chevron_right, color: t.textSecondary),
          onTap: () => context.push(path),
        );
    return Scaffold(
      appBar: const MainAppBar(title: 'Menu'),
      body: ListView(
        children: [
          if (rooms) item(Icons.meeting_room_outlined, 'Salles libres', '/salles'),
          item(Icons.workspace_premium_outlined, 'Clubs', '/clubs'),
          item(Icons.groups_outlined, 'Groupes', '/groupes'),
          if (courses) item(Icons.school_outlined, 'Cours', '/cours'),
          if (user.role.json == 'Delegue' && user.isVerified) item(Icons.supervisor_account_outlined, 'Ma classe', '/delegue'),
          item(Icons.inventory_2_outlined, 'Mes dépôts', '/ressources/mes-depots'),
          if (announce) item(Icons.campaign_outlined, 'Mes annonces', '/annonces/mes-annonces'),
          if (isModerator(user)) item(Icons.shield_outlined, 'Modération', '/moderation'),
          if (user.role == UserRole.admin) item(Icons.admin_panel_settings_outlined, 'Administration (site)', '/admin'),
          item(Icons.notifications_none, 'Notifications', '/notifications'),
          const Divider(),
          item(Icons.person_outline, 'Mon profil', '/profil'),
          item(Icons.badge_outlined, 'Moi', '/moi'),
          item(Icons.settings_outlined, 'Paramètres', '/parametres'),
        ],
      ),
    );
  }
}
