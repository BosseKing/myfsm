import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';

const _categoryLabels = {
  NotificationCategory.demandesConnexion: 'Demandes de connexion',
  NotificationCategory.activiteReseau: 'Activité du réseau',
  NotificationCategory.commentaires: 'Commentaires',
  NotificationCategory.invitations: 'Invitations',
  NotificationCategory.clubsGroupes: 'Clubs et groupes',
  NotificationCategory.annonces: 'Annonces',
  NotificationCategory.annoncesImportantes: 'Annonces importantes',
  NotificationCategory.rappels: 'Rappels',
  NotificationCategory.moderation: 'Modération',
  NotificationCategory.compte: 'Compte',
  NotificationCategory.coursDevoirs: 'Cours : devoirs',
  NotificationCategory.coursContenu: 'Cours : contenus',
};

final _settingsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).notifications.notificationSettings()));

/// Paramètres : notifications (par catégorie, heures calmes) et mot de passe.
class SettingsPage extends ConsumerWidget {
  const SettingsPage({super.key});

  Future<void> _save(BuildContext context, WidgetRef ref, SettingsDto s, {Map<NotificationCategory, DeliveryMode>? change, bool? quiet}) async {
    final modes = {for (final c in s.categories) (c.category.json as String): (change?[c.category] ?? c.mode)};
    try {
      await guard(ref.read(apiProvider).notifications.saveNotificationSettings(
            body: SettingsRequest(modes: modes, quietEnabled: quiet ?? s.quietEnabled, quietStart: s.quietStart, quietEnd: s.quietEnd),
          ));
      ref.invalidate(_settingsProvider);
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final settings = ref.watch(_settingsProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('Paramètres')),
      body: AsyncView(
        value: settings,
        onRetry: () => ref.invalidate(_settingsProvider),
        builder: (s) => ListView(
          padding: const EdgeInsets.only(bottom: Space.s7),
          children: [
            const _Section('Notifications'),
            for (final c in s.categories)
              SwitchListTile(
                title: Text(_categoryLabels[c.category] ?? '${c.category.json}'),
                subtitle: c.canDisable ? null : const Text('Toujours activé'),
                value: c.mode != DeliveryMode.desactive,
                onChanged: c.canDisable ? (on) => _save(context, ref, s, change: {c.category: on ? DeliveryMode.appli : DeliveryMode.desactive}) : null,
              ),
            SwitchListTile(
              title: const Text('Heures calmes'),
              subtitle: Text('Pas de notification de ${s.quietStart} à ${s.quietEnd}'),
              value: s.quietEnabled,
              onChanged: (on) => _save(context, ref, s, quiet: on),
            ),
            const _Section('Sécurité'),
            ListTile(
              leading: const Icon(Icons.lock_outline),
              title: const Text('Changer mon mot de passe'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => showModalBottomSheet<void>(context: context, isScrollControlled: true, showDragHandle: true, builder: (_) => const _PasswordSheet()),
            ),
          ],
        ),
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

class _PasswordSheet extends ConsumerStatefulWidget {
  const _PasswordSheet();

  @override
  ConsumerState<_PasswordSheet> createState() => _PasswordSheetState();
}

class _PasswordSheetState extends ConsumerState<_PasswordSheet> {
  final _current = TextEditingController(), _next = TextEditingController();
  bool _tried = false, _busy = false;
  Object? _error;

  @override
  void dispose() {
    _current.dispose();
    _next.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() => _tried = true);
    if (_current.text.isEmpty || _next.text.length < 8) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final auth = await guard(ref.read(apiProvider).auth.changePassword(
            body: ChangePasswordRequest(currentPassword: _current.text, newPassword: _next.text, confirmPassword: _next.text),
          ));
      ref.read(sessionProvider.notifier).apply(auth);
      if (mounted) {
        Navigator.pop(context);
        showToast(context, 'Mot de passe modifié.');
      }
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Padding(
        padding: EdgeInsets.fromLTRB(Space.s5, 0, Space.s5, Space.s5 + MediaQuery.viewInsetsOf(context).bottom),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text('Changer mon mot de passe', style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: Space.s4),
          if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
          PasswordField(label: 'Mot de passe actuel', controller: _current, error: _tried && _current.text.isEmpty ? 'Indiquez votre mot de passe actuel.' : null),
          const SizedBox(height: Space.s3),
          PasswordField(label: 'Nouveau mot de passe', controller: _next, newPassword: true, hint: '8 caractères minimum.', error: _tried && _next.text.length < 8 ? '8 caractères minimum.' : null),
          const SizedBox(height: Space.s4),
          FilledButton(onPressed: _busy ? null : _submit, child: const Text('Enregistrer')),
        ]),
      );
}
