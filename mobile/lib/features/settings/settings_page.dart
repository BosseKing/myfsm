import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import '../account/account_pages.dart' show verificationLabels;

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

const _roleInClub = {CommunityRole.redacteur: 'Rédacteur', CommunityRole.admin: 'Admin', CommunityRole.responsable: 'Responsable'};
const _requestPolicies = {RequestPolicy.tousLesComptes: 'Tout le monde', RequestPolicy.connexionsDeMesConnexions: 'Les connexions de mes connexions'};
const _connectionVisibilities = {
  ConnectionsVisibility.tousLesComptes: 'Tout le monde',
  ConnectionsVisibility.mesConnexions: 'Mes connexions',
  ConnectionsVisibility.moiSeul: 'Moi seul',
};

final _settingsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).notifications.notificationSettings()));
final _clubsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).communities.myConfirmedClubs()));
final _privacyProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).profiles.getMyProfile()));
final _blocksProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).connections.listBlocks()));

/// Paramètres (comme le site) : compte, classe, notifications, clubs, confidentialité, comptes bloqués, sécurité.
class SettingsPage extends ConsumerWidget {
  const SettingsPage({super.key});

  Future<void> _saveNotifications(BuildContext context, WidgetRef ref, SettingsDto s, {Map<NotificationCategory, DeliveryMode>? change, bool? quiet}) async {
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

  /// Action simple avec message de réussite ; les erreurs s'affichent dans un message en bas d'écran.
  Future<void> _run(BuildContext context, Future<void> Function() action, [String? done]) async {
    try {
      await action();
      if (context.mounted && done != null) showToast(context, done);
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  Future<bool> _confirm(BuildContext context, String title, {String action = 'Confirmer', bool danger = false}) async =>
      await showDialog<bool>(
        context: context,
        builder: (dialog) => AlertDialog(
          title: Text(title),
          actions: [
            TextButton(onPressed: () => Navigator.pop(dialog, false), child: const Text('Annuler')),
            FilledButton(
              onPressed: () => Navigator.pop(dialog, true),
              style: danger ? FilledButton.styleFrom(backgroundColor: dialog.tokens.danger) : null,
              child: Text(action),
            ),
          ],
        ),
      ) ??
      false;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final t = context.tokens;
    final student = user.role == UserRole.etudiant || user.role == UserRole.delegue;
    final full = !student || user.isVerified;
    final settings = ref.watch(_settingsProvider);
    final api = ref.read(apiProvider);

    Widget info(String label, String value) => ListTile(dense: true, title: Text(label), subtitle: Text(value));
    Widget link(IconData icon, String label, VoidCallback onTap, {Color? color}) => ListTile(
          leading: Icon(icon, color: color),
          title: Text(label, style: color != null ? TextStyle(color: color) : null),
          trailing: color == null ? const Icon(Icons.chevron_right) : null,
          onTap: onTap,
        );

    return Scaffold(
      appBar: AppBar(title: const Text('Paramètres')),
      body: RefreshIndicator(
        onRefresh: () async {
          ref.invalidate(_settingsProvider);
          ref.invalidate(_clubsProvider);
          ref.invalidate(_privacyProvider);
          ref.invalidate(_blocksProvider);
          await ref.read(sessionProvider.notifier).reloadUser();
        },
        child: ListView(
          padding: const EdgeInsets.only(bottom: Space.s7),
          children: [
            if (student && !user.isVerified)
              Padding(
                padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, 0),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  const NoticeBox('Compte non vérifié : confirmez votre adresse universitaire pour accéder à tout myFsm (ou demandez à votre délégué de valider votre compte).',
                      success: false),
                  TextButton(onPressed: () => context.push('/verification'), child: const Text('Vérifier mon compte')),
                ]),
              ),
            const _Section('Compte'),
            info('E-mail', user.email),
            if (user.universityEmail != null) info('Adresse universitaire', user.universityEmail!),
            if (student && user.isVerified && user.verificationMethod != null) info('Vérification', verificationLabels[user.verificationMethod] ?? ''),

            if (student) ...[
              const _Section('Classe'),
              info('Ma classe', user.group?.fullName ?? 'Aucune classe'),
              if (user.canChangeGroup)
                link(Icons.swap_horiz, 'Changer de classe', () => context.push('/classe'))
              else
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: Space.s4),
                  child: Text('Prochain changement possible le ${formatDate(user.nextGroupChangeAllowedAt)} (un changement par mois).',
                      style: Theme.of(context).textTheme.bodySmall),
                ),
              if (user.role == UserRole.delegue && user.isVerified) link(Icons.how_to_reg_outlined, 'Valider les comptes de ma classe', () => context.push('/delegue')),
            ],

            if (!user.mustChangePassword && !user.mustReselectGroup) ...[
              const _Section('Notifications'),
              ...settings.when(
                loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 48))],
                error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e, onRetry: () => ref.invalidate(_settingsProvider)))],
                data: (s) => [
                  for (final c in s.categories)
                    SwitchListTile(
                      title: Text(_categoryLabels[c.category] ?? '${c.category.json}'),
                      subtitle: c.canDisable ? null : const Text('Toujours activé'),
                      value: c.mode != DeliveryMode.desactive,
                      onChanged: c.canDisable ? (on) => _saveNotifications(context, ref, s, change: {c.category: on ? DeliveryMode.appli : DeliveryMode.desactive}) : null,
                    ),
                  SwitchListTile(
                    title: const Text('Heures calmes'),
                    subtitle: Text('Pas de notification de ${s.quietStart} à ${s.quietEnd}'),
                    value: s.quietEnabled,
                    onChanged: (on) => _saveNotifications(context, ref, s, quiet: on),
                  ),
                ],
              ),
            ],

            if (full) ...[
              const _Section('Clubs'),
              ...ref.watch(_clubsProvider).when(
                    loading: () => [const SizedBox.shrink()],
                    error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                    data: (clubs) => clubs.isEmpty
                        ? [
                            Padding(
                              padding: const EdgeInsets.symmetric(horizontal: Space.s4),
                              child: Text('Aucune participation confirmée. Sur la page d\'un club, « Je suis membre » : le club confirmera.',
                                  style: Theme.of(context).textTheme.bodySmall),
                            ),
                          ]
                        : [
                            for (final c in clubs)
                              ListTile(
                                leading: PersonAvatar(name: c.name, url: c.imageUrl, size: 36),
                                title: Text(c.name),
                                subtitle: Text([_roleInClub[c.role], c.position].whereType<String>().where((x) => x.isNotEmpty).join(' · ').ifEmpty('Membre')),
                                onTap: () => context.push('/clubs/${c.slug}'),
                              ),
                          ],
                  ),

              const _Section('Confidentialité'),
              SwitchListTile(
                title: const Text('Ne pas apparaître dans les recherches'),
                subtitle: const Text('On ne pourra plus vous trouver par votre nom pour vous inviter dans un groupe, et vous n\'apparaissez pas dans les suggestions.'),
                value: user.hideFromSearch,
                onChanged: (v) => _run(context, () async {
                  await guard(api.me.setSearchVisibility(body: SearchVisibilityRequest(hidden: v)));
                  await ref.read(sessionProvider.notifier).reloadUser();
                }),
              ),
              ...ref.watch(_privacyProvider).when(
                    loading: () => [const SizedBox.shrink()],
                    error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                    data: (p) {
                      final privacy = p.privacy;
                      if (privacy == null) return const <Widget>[];
                      Future<void> save(PrivacyRequest body) => _run(context, () async {
                            await guard(api.profiles.setMyPrivacy(body: body));
                            ref.invalidate(_privacyProvider);
                          }, 'Réglage enregistré.');
                      return [
                        ListTile(
                          title: const Text('Qui peut m\'envoyer une demande de connexion'),
                          subtitle: Text(_requestPolicies[privacy.requestPolicy] ?? ''),
                          trailing: const Icon(Icons.expand_more),
                          onTap: () async {
                            final v = await _choose(context, 'Demandes de connexion', _requestPolicies, privacy.requestPolicy);
                            if (v != null) await save(PrivacyRequest(requestPolicy: v, connectionsVisibility: privacy.connectionsVisibility));
                          },
                        ),
                        ListTile(
                          title: const Text('Qui voit la liste de mes connexions'),
                          subtitle: Text(_connectionVisibilities[privacy.connectionsVisibility] ?? ''),
                          trailing: const Icon(Icons.expand_more),
                          onTap: () async {
                            final v = await _choose(context, 'Liste de mes connexions', _connectionVisibilities, privacy.connectionsVisibility,
                                hint: '« Moi seul » : les autres voient seulement le nombre de connexions en commun.');
                            if (v != null) await save(PrivacyRequest(requestPolicy: privacy.requestPolicy, connectionsVisibility: v));
                          },
                        ),
                      ];
                    },
                  ),

              const _Section('Comptes bloqués'),
              ...ref.watch(_blocksProvider).when(
                    loading: () => [const SizedBox.shrink()],
                    error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                    data: (people) => people.isEmpty
                        ? [Padding(padding: const EdgeInsets.symmetric(horizontal: Space.s4), child: Text('Aucun compte bloqué.', style: Theme.of(context).textTheme.bodySmall))]
                        : [
                            for (final p in people)
                              ListTile(
                                leading: PersonAvatar(name: p.name, url: p.avatarUrl, size: 36),
                                title: Text(p.name),
                                trailing: OutlinedButton(
                                  onPressed: () async {
                                    if (!await _confirm(context, 'Débloquer ${p.name} ?', action: 'Débloquer')) return;
                                    if (!context.mounted) return;
                                    await _run(context, () async {
                                      await guard(api.connections.unblockUser(userId: p.userId));
                                      ref.invalidate(_blocksProvider);
                                    }, 'Compte débloqué.');
                                  },
                                  child: const Text('Débloquer'),
                                ),
                              ),
                          ],
                  ),
            ],

            const _Section('Sécurité'),
            link(Icons.lock_outline, 'Changer de mot de passe', () => context.push('/mot-de-passe')),
            link(Icons.devices_outlined, 'Déconnecter tous mes appareils', () async {
              if (!await _confirm(context, 'Déconnecter tous vos appareils, y compris celui-ci ?', action: 'Déconnecter', danger: true)) return;
              if (!context.mounted) return;
              await _run(context, () async {
                await guard(api.auth.logoutAllDevices());
                await ref.read(sessionProvider.notifier).logout();
              });
            }),
            link(Icons.logout, 'Se déconnecter', () => ref.read(sessionProvider.notifier).logout(), color: t.danger),
          ],
        ),
      ),
    );
  }

  Future<T?> _choose<T>(BuildContext context, String title, Map<T, String> options, T current, {String? hint}) => showModalBottomSheet<T>(
        context: context,
        showDragHandle: true,
        builder: (sheet) => SafeArea(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Padding(padding: const EdgeInsets.fromLTRB(Space.s5, 0, Space.s5, Space.s2), child: Text(title, style: Theme.of(sheet).textTheme.titleLarge)),
            for (final e in options.entries)
              ListTile(
                title: Text(e.value),
                trailing: e.key == current ? Icon(Icons.check, color: sheet.tokens.accent) : null,
                onTap: () => Navigator.pop(sheet, e.key),
              ),
            if (hint != null) Padding(padding: const EdgeInsets.all(Space.s4), child: Text(hint, style: Theme.of(sheet).textTheme.bodySmall)),
          ]),
        ),
      );
}

extension on String {
  String ifEmpty(String other) => isEmpty ? other : this;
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
