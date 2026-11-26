import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/report_sheet.dart';
import '../resources/resources_pages.dart' show ResourceRow;

final _resourceQueueProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).resources.getModerationQueue()));
final _commentQueueProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).interactions.getInteractionCommentQueue(module: 'Announcements', scope: null)));

/// Délégué vérifié (sa filière, son niveau) ou administration : peut modérer.
bool isModerator(CurrentUserResponse u) => u.role == UserRole.admin || (u.role == UserRole.delegue && u.isVerified);

/// Modération (comme le site) : ressources signalées ou masquées, commentaires signalés sous les annonces.
/// Les files réservées à l'administration (annonces, clubs, réseau) restent sur le site.
class ModerationPage extends ConsumerStatefulWidget {
  const ModerationPage({super.key});

  @override
  ConsumerState<ModerationPage> createState() => _ModerationPageState();
}

class _ModerationPageState extends ConsumerState<ModerationPage> {
  String _tab = 'ressources';

  Future<void> _decide(InteractionComment c, String decision, {ReportReason? reason}) async {
    try {
      await guard(ref.read(apiProvider).interactions.moderateInteractionComment(id: c.id, decision: decision, body: CommentDecisionRequest(reason: reason, note: null)));
      ref.invalidate(_commentQueueProvider);
      if (mounted) showToast(context, decision == 'remove' ? 'Commentaire retiré.' : 'C\'est fait.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(currentUserProvider);
    final text = Theme.of(context).textTheme;
    if (!isModerator(user)) {
      return Scaffold(appBar: AppBar(title: const Text('Modération')), body: const EmptyState(icon: Icons.lock_outline, title: 'Réservé aux délégués et à l\'administration'));
    }
    return Scaffold(
      appBar: AppBar(title: const Text('Modération')),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s2),
          child: SegmentedButton<String>(
            segments: const [ButtonSegment(value: 'ressources', label: Text('Ressources')), ButtonSegment(value: 'commentaires', label: Text('Commentaires'))],
            selected: {_tab},
            showSelectedIcon: false,
            onSelectionChanged: (s) => setState(() => _tab = s.first),
          ),
        ),
        if (user.role == UserRole.admin)
          ListTile(
            dense: true,
            leading: const Icon(Icons.admin_panel_settings_outlined),
            title: const Text('Annonces, clubs et groupes, réseau'),
            subtitle: const Text('Files de l\'administration : sur le site'),
            trailing: const Icon(Icons.open_in_new, size: 18),
            onTap: () => openExternal(context, webUrl('/moderation?onglet=annonces').toString()),
          ),
        Expanded(
          child: _tab == 'ressources'
              ? RefreshIndicator(
                  onRefresh: () => ref.refresh(_resourceQueueProvider.future),
                  child: AsyncView(
                    value: ref.watch(_resourceQueueProvider),
                    onRetry: () => ref.invalidate(_resourceQueueProvider),
                    builder: (items) => items.isEmpty
                        ? ListView(children: const [EmptyState(icon: Icons.check_circle_outline, title: 'Rien à modérer', text: 'Aucune ressource signalée pour l\'instant.')])
                        : ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
                            Padding(
                              padding: const EdgeInsets.symmetric(horizontal: Space.s4),
                              child: Text('Ressources masquées automatiquement (3 signalements) ou signalées. Ouvrez-les pour les retirer ou les remettre en ligne.', style: text.bodySmall),
                            ),
                            for (final q in items) ...[
                              ResourceRow(q.resource),
                              Padding(
                                padding: const EdgeInsets.fromLTRB(Space.s4, Space.s1, Space.s4, Space.s3),
                                child: Text(
                                  [
                                    '${q.reportCount} signalement${q.reportCount > 1 ? 's' : ''}',
                                    ...q.reasons.entries.map((e) => '${reasonLabel(ReportReason.fromJson(e.key))} · ${e.value}'),
                                    'déposant : ${q.realUploader}',
                                    ...q.comments.map((c) => '« $c »'),
                                  ].join('\n'),
                                  style: text.bodySmall,
                                ),
                              ),
                            ],
                          ]),
                  ),
                )
              : RefreshIndicator(
                  onRefresh: () => ref.refresh(_commentQueueProvider.future),
                  child: AsyncView(
                    value: ref.watch(_commentQueueProvider),
                    onRetry: () => ref.invalidate(_commentQueueProvider),
                    builder: (items) => items.isEmpty
                        ? ListView(children: const [EmptyState(icon: Icons.check_circle_outline, title: 'Rien à modérer', text: 'Aucun commentaire signalé.')])
                        : ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
                            for (final i in items)
                              Card(
                                margin: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, 0),
                                child: Padding(
                                  padding: const EdgeInsets.all(Space.s3),
                                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                    Text('${i.comment.author.name}${i.contentLabel != null ? ' · ${i.contentLabel}' : ''}', style: text.bodySmall),
                                    const SizedBox(height: Space.s1),
                                    Text(i.comment.body ?? '(retiré)'),
                                    if (i.reasons.isNotEmpty)
                                      Text(i.reasons.entries.map((e) => '${reasonLabel(ReportReason.fromJson(e.key))} · ${e.value}').join(', '), style: text.bodySmall),
                                    for (final c in i.reportComments) Text('« $c »', style: text.bodySmall),
                                    Wrap(spacing: Space.s2, children: [
                                      TextButton(onPressed: () => context.push('/annonces/${i.content.id}'), child: const Text('Voir l\'annonce')),
                                      TextButton(
                                        onPressed: () => _decide(i.comment, 'remove', reason: ReportReason.inapproprie),
                                        child: Text('Retirer', style: TextStyle(color: context.tokens.danger)),
                                      ),
                                      TextButton(
                                        onPressed: () => _decide(i.comment, i.comment.status == InteractionCommentStatus.masque ? 'restore' : 'dismiss'),
                                        child: Text(i.comment.status == InteractionCommentStatus.masque ? 'Rétablir' : 'Rejeter les signalements'),
                                      ),
                                    ]),
                                  ]),
                                ),
                              ),
                          ]),
                  ),
                ),
        ),
      ]),
    );
  }
}
