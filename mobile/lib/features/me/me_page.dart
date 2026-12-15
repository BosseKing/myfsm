import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/theme_mode.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/server_settings.dart';

const _roleLabels = {UserRole.etudiant: 'Étudiant', UserRole.delegue: 'Délégué', UserRole.enseignant: 'Enseignant', UserRole.admin: 'Administration'};

/// « Moi » : profil court, apparence, déconnexion.
class MePage extends ConsumerWidget {
  const MePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final mode = ref.watch(themeModeProvider);
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(title: const Text('Moi')),
      body: ListView(
        padding: const EdgeInsets.only(bottom: Space.s7),
        children: [
          Container(
            color: t.surface,
            padding: const EdgeInsets.all(Space.s5),
            child: Row(children: [
              PersonAvatar(name: user.fullName, size: 64),
              const SizedBox(width: Space.s4),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(user.fullName, style: text.titleLarge),
                  Text(user.group?.fullName ?? _roleLabels[user.role] ?? '', style: text.bodySmall),
                  Text(user.email, style: text.bodySmall),
                  const SizedBox(height: Space.s2),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
                    decoration: BoxDecoration(color: user.isLimited ? t.sunSoft : t.mintSoft, borderRadius: BorderRadius.circular(Radii.pill)),
                    child: Text(user.isLimited ? 'Compte non vérifié' : 'Compte vérifié',
                        style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: user.isLimited ? t.sunInk : t.mintInk)),
                  ),
                ]),
              ),
            ]),
          ),
          if (user.isLimited)
            ListTile(
              leading: const Icon(Icons.verified_user_outlined),
              title: const Text('Vérifier mon compte'),
              subtitle: const Text('Code envoyé sur votre adresse universitaire'),
              onTap: () => context.push('/verification'),
            ),
          ListTile(
            leading: const Icon(Icons.person_outline),
            title: const Text('Modifier mon profil'),
            subtitle: const Text('Photo, bannière, bio, compétences, liens'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => context.push('/profil/modifier'),
          ),
          ListTile(
            leading: const Icon(Icons.settings_outlined),
            title: const Text('Paramètres'),
            subtitle: const Text('Classe, notifications, confidentialité, sécurité'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => context.push('/parametres'),
          ),
          const _Section('Apparence'),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.s4),
            child: SegmentedButton<ThemeMode>(
              segments: const [
                ButtonSegment(value: ThemeMode.system, label: Text('Automatique'), icon: Icon(Icons.brightness_auto_outlined)),
                ButtonSegment(value: ThemeMode.light, label: Text('Clair'), icon: Icon(Icons.light_mode_outlined)),
                ButtonSegment(value: ThemeMode.dark, label: Text('Sombre'), icon: Icon(Icons.dark_mode_outlined)),
              ],
              selected: {mode},
              showSelectedIcon: false,
              onSelectionChanged: (s) => ref.read(themeModeProvider.notifier).set(s.first),
            ),
          ),
          const SizedBox(height: Space.s5),
          const Center(child: ServerLink()),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.s4),
            child: OutlinedButton.icon(
              onPressed: () => ref.read(sessionProvider.notifier).logout(),
              icon: Icon(Icons.logout, color: t.danger),
              label: Text('Se déconnecter', style: TextStyle(color: t.danger)),
            ),
          ),
        ],
      ),
    );
  }
}

class _Section extends StatelessWidget {
  const _Section(this.text);
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(Space.s4, Space.s5, Space.s4, Space.s2),
        child: Text(text, style: Theme.of(context).textTheme.labelMedium),
      );
}
