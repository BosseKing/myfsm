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

/// Bouton « Publier » unique (comme le site) : réseau, club ou groupe ; annonces et ressources sur le site.
Future<void> showPublishSheet(BuildContext context) => showModalBottomSheet<void>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (_) => const _PublishSheet(),
    );

final _placesProvider = FutureProvider.autoDispose((ref) async {
  final api = ref.read(apiProvider).communities;
  final all = [...await guard(api.myClubs()), ...await guard(api.myGroups())];
  // Club : équipe (rédacteur, admin, responsable) ; groupe : membre confirmé. Le serveur vérifie toujours.
  return all
      .where((c) => c.status == CommunityStatus.actif && (c.kind == CommunityKind.club ? c.myRole != CommunityRole.aucun : c.myMembership == Membership.confirme))
      .toList();
});

class _PublishSheet extends ConsumerWidget {
  const _PublishSheet();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final places = ref.watch(_placesProvider).value ?? const <CommunitySummary>[];
    final t = context.tokens;
    void go(String path) {
      Navigator.pop(context);
      context.push(path);
    }

    if (user.isLimited) {
      return const Padding(padding: EdgeInsets.all(Space.s5), child: Text('Vérifiez votre adresse universitaire pour publier.'));
    }
    Widget choice(IconData icon, String title, String text, VoidCallback onTap) => ListTile(
          leading: CircleAvatar(backgroundColor: t.accentSoft, child: Icon(icon, color: t.accent, size: 20)),
          title: Text(title, style: const TextStyle(fontWeight: FontWeight.w600)),
          subtitle: Text(text),
          trailing: const Icon(Icons.chevron_right),
          onTap: onTap,
        );
    return SafeArea(
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * .8),
        child: ListView(shrinkWrap: true, children: [
          Padding(padding: const EdgeInsets.fromLTRB(Space.s5, 0, Space.s5, Space.s2), child: Text('Publier', style: Theme.of(context).textTheme.titleLarge)),
          choice(Icons.groups_outlined, 'Publication sur le réseau', 'Pour vos connexions ou toute la FSM', () => go('/publier/reseau')),
          for (final c in places)
            choice(c.kind == CommunityKind.club ? Icons.workspace_premium_outlined : Icons.group_outlined, c.name,
                c.kind == CommunityKind.club ? 'Publication du club' : 'Publication du groupe', () => go('/publier/communaute/${c.id}?nom=${Uri.encodeComponent(c.name)}')),
          choice(Icons.campaign_outlined, 'Annonce ou ressource', 'Sur le site (pièces jointes, ciblage)', () {
            Navigator.pop(context);
            openExternal(context, webUrl('/').toString());
          }),
          const SizedBox(height: Space.s3),
        ]),
      ),
    );
  }
}

/// Publication dans un club ou un groupe (texte ; images et vidéos sur le site pour l'instant).
class CommunityComposerPage extends ConsumerStatefulWidget {
  const CommunityComposerPage({super.key, required this.communityId, required this.name});
  final String communityId, name;

  @override
  ConsumerState<CommunityComposerPage> createState() => _CommunityComposerPageState();
}

class _CommunityComposerPageState extends ConsumerState<CommunityComposerPage> {
  final _text = TextEditingController();
  bool _busy = false;

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  Future<void> _publish() async {
    if (_text.text.trim().isEmpty) return;
    setState(() => _busy = true);
    try {
      final dto = await guard(ref.read(apiProvider).communities.createPost(
            id: widget.communityId,
            body: PostRequest(body: _text.text.trim(), imageIds: null, videoId: null, videoLink: null, kind: null, eventStartsAt: null, eventPlace: null, resourceIds: null),
          ));
      if (!mounted) return;
      showToast(context, 'Publication en ligne.');
      context.pushReplacement('/publications/${dto.post.id}');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(
          title: Text('Publier dans ${widget.name}', overflow: TextOverflow.ellipsis),
          actions: [
            Padding(
              padding: const EdgeInsets.only(right: Space.s3),
              child: FilledButton(onPressed: _busy ? null : _publish, style: FilledButton.styleFrom(minimumSize: const Size(0, 38)), child: const Text('Publier')),
            ),
          ],
        ),
        body: Padding(
          padding: const EdgeInsets.all(Space.s4),
          child: TextField(
            controller: _text,
            autofocus: true,
            minLines: 8,
            maxLines: 16,
            maxLength: 5000,
            textCapitalization: TextCapitalization.sentences,
            decoration: const InputDecoration(hintText: 'Quoi de neuf ?'),
          ),
        ),
      );
}
