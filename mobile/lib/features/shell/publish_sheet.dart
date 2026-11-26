import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/config.dart';
import '../../core/upload.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import 'attachments.dart';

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

/// Le serveur dit qui peut publier une annonce (enseignant, délégué, administration) — comme le site.
final _announceProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).announcements.getPublishOptions()));

class _PublishSheet extends ConsumerWidget {
  const _PublishSheet();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final places = ref.watch(_placesProvider).value ?? const <CommunitySummary>[];
    final t = context.tokens;
    // Routeur pris avant de fermer la fenêtre : son contexte n'est plus utilisable ensuite.
    void go(String path) {
      final router = GoRouter.of(context);
      Navigator.pop(context);
      router.push(path);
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
          choice(Icons.upload_file_outlined, 'Déposer une ressource', 'Cours, TD, résumé, examen…', () => go('/ressources/deposer')),
          if (ref.watch(_announceProvider).value?.canPublish ?? false)
            choice(Icons.campaign_outlined, 'Annonce', 'Sur le site (pièces jointes, ciblage)', () async {
              await openExternal(context, webUrl('/annonces/nouvelle').toString());
              if (context.mounted) Navigator.pop(context);
            }),
          const SizedBox(height: Space.s3),
        ]),
      ),
    );
  }
}

/// Publication dans un club ou un groupe : texte, photos, lien vidéo, ressources jointes.
class CommunityComposerPage extends ConsumerStatefulWidget {
  const CommunityComposerPage({super.key, required this.communityId, required this.name});
  final String communityId, name;

  @override
  ConsumerState<CommunityComposerPage> createState() => _CommunityComposerPageState();
}

class _CommunityComposerPageState extends ConsumerState<CommunityComposerPage> {
  final _text = TextEditingController();
  final _attachments = Attachments();
  bool _busy = false;

  @override
  void dispose() {
    _text.dispose();
    _attachments.dispose();
    super.dispose();
  }

  Future<String> _uploadImage(WidgetRef ref, LocalFile file) async => UploadedImageResponse.fromJson(
          await uploadFiles(ref.read(dioProvider), '/api/posts/images', [file], fields: {'communityId': widget.communityId}))
      .imageId;

  Future<void> _publish() async {
    final a = _attachments;
    if (_text.text.trim().isEmpty && a.isEmpty) return showToast(context, 'Écrivez un texte ou ajoutez une photo.');
    if (a.busy) return showToast(context, 'Patientez : les photos sont en cours d\'envoi.');
    setState(() => _busy = true);
    try {
      final dto = await guard(ref.read(apiProvider).communities.createPost(
            id: widget.communityId,
            body: PostRequest(
                body: _text.text.trim(), imageIds: a.imageIds, videoId: null, videoLink: a.videoUrl, kind: null, eventStartsAt: null, eventPlace: null, resourceIds: a.resourceIds),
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
        body: ListView(
          padding: const EdgeInsets.all(Space.s4),
          children: [
            TextField(
              controller: _text,
              autofocus: true,
              minLines: 6,
              maxLines: 14,
              maxLength: 5000,
              textCapitalization: TextCapitalization.sentences,
              decoration: const InputDecoration(hintText: 'Quoi de neuf ?'),
            ),
            AttachmentsEditor(attachments: _attachments, upload: _uploadImage),
          ],
        ),
      );
}
