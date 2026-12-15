import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/markdown_view.dart';
import '../../core/widgets/report_sheet.dart';
import '../home/feed_controller.dart' show feedProvider;
import '../comments/comments_section.dart';
import '../home/feed_cards.dart' show roleBadge;

final _announcementProvider = FutureProvider.autoDispose.family<AnnouncementDetail, String>((ref, id) => guard(ref.read(apiProvider).announcements.getAnnouncement(id: id)));

const _categories = {
  AnnouncementCategory.information: 'Information',
  AnnouncementCategory.examen: 'Examen',
  AnnouncementCategory.changementEmploiDuTemps: "Changement d'emploi du temps",
  AnnouncementCategory.absence: 'Absence',
  AnnouncementCategory.evenement: 'Événement',
};

/// Menu « ⋯ » d'une annonce (comme le site) : modifier, commentaires, versions précédentes, supprimer (auteur) ;
/// signaler (lecteurs) ; retirer ou classer les signalements (modération).
class _AnnouncementMenu extends ConsumerWidget {
  const _AnnouncementMenu({required this.d, required this.onChanged});
  final AnnouncementDetail d;
  final VoidCallback onChanged;

  Future<void> _run(BuildContext context, WidgetRef ref, String action) async {
    final api = ref.read(apiProvider).announcements;
    final a = d.announcement;
    try {
      switch (action) {
        case 'edit':
          await context.push('/annonces/${a.id}/modifier');
        case 'comments':
          await guard(api.setAnnouncementCommentsEnabled(id: a.id, body: CommentsEnabledRequest(enabled: !d.commentsEnabled)));
        case 'history':
          final revisions = await guard(api.getAnnouncementRevisions(id: a.id));
          if (!context.mounted) return;
          await showModalBottomSheet<void>(
            context: context,
            showDragHandle: true,
            isScrollControlled: true,
            builder: (sheet) => DraggableScrollableSheet(
              expand: false,
              builder: (_, controller) => ListView(controller: controller, padding: const EdgeInsets.all(Space.s4), children: [
                Text('Versions précédentes', style: Theme.of(sheet).textTheme.titleLarge),
                for (final r in revisions) ...[
                  const SizedBox(height: Space.s4),
                  Text('Du ${formatDateTime(r.publishedAt)} au ${formatDateTime(r.replacedAt)}', style: Theme.of(sheet).textTheme.bodySmall),
                  Text(r.title, style: Theme.of(sheet).textTheme.titleMedium),
                  MarkdownView(r.body),
                  const Divider(),
                ],
              ]),
            ),
          );
          return;
        case 'report':
          await showReportSheet(
            context,
            title: 'Signaler cette annonce',
            send: (reason, comment) => guard(ref.read(apiProvider).interactions.reportInteractionContent(
                body: InteractionContentReport(content: ContentRef(module: 'Announcements', type: 'Annonce', id: a.id), reason: reason, comment: comment))),
          );
        case 'remove':
          final reason = await showModalBottomSheet<ReportReason>(
            context: context,
            showDragHandle: true,
            builder: (sheet) => SafeArea(
              child: Column(mainAxisSize: MainAxisSize.min, children: [
                const Padding(padding: EdgeInsets.only(bottom: Space.s2), child: Text('Retirer cette annonce : motif', style: TextStyle(fontWeight: FontWeight.w600))),
                for (final e in contentReasons.entries) ListTile(title: Text(e.value), onTap: () => Navigator.pop(sheet, e.key)),
              ]),
            ),
          );
          if (reason == null) return;
          await guard(api.removeAnnouncement(id: a.id, body: ContentModerationRequest(reason: reason, note: null)));
          if (context.mounted) showToast(context, 'Annonce retirée.');
        case 'dismiss':
          await guard(api.dismissAnnouncementReports(id: a.id, body: const ContentModerationRequest(reason: null, note: null)));
          if (context.mounted) showToast(context, 'Signalements classés.');
        case 'delete':
          if (!await confirmAction(context, 'Supprimer définitivement cette annonce ?', action: 'Supprimer', danger: true)) return;
          await guard(api.deleteAnnouncement(id: a.id));
          ref.invalidate(feedProvider);
          if (!context.mounted) return;
          showToast(context, 'Annonce supprimée.');
          context.pop();
          return;
      }
      onChanged();
      ref.invalidate(feedProvider);
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final a = d.announcement;
    final online = a.status == AnnouncementStatus.visible;
    final items = {
      if (d.canEdit) 'edit': 'Modifier',
      if (d.canEdit) 'comments': d.commentsEnabled ? 'Désactiver les commentaires' : 'Réactiver les commentaires',
      if (a.editedAt != null) 'history': 'Voir les versions précédentes',
      if (!a.isMine && online && !d.reportedByMe) 'report': 'Signaler',
      if (d.canModerate && online && !a.isMine) 'remove': 'Retirer (motif)',
      if (d.canModerate && d.reportCount > 0) 'dismiss': 'Classer les signalements',
      if (d.canEdit) 'delete': 'Supprimer',
    };
    if (items.isEmpty) return const SizedBox.shrink();
    return PopupMenuButton<String>(
      tooltip: "Plus d'actions",
      onSelected: (v) => _run(context, ref, v),
      itemBuilder: (_) => [
        for (final e in items.entries)
          PopupMenuItem(value: e.key, child: Text(e.value, style: e.key == 'delete' || e.key == 'remove' ? TextStyle(color: context.tokens.danger) : null)),
      ],
    );
  }
}

/// Une annonce : auteur et rôle, catégorie, classes visées, texte mis en forme, pièces jointes, commentaires.
class AnnouncementPage extends ConsumerWidget {
  const AnnouncementPage({super.key, required this.id});
  final String id;

  Future<void> _openFile(BuildContext context, WidgetRef ref, AttachmentDto f) async {
    try {
      final api = ref.read(apiProvider).announcements;
      final url = await guard(f.previewable ? api.getAnnouncementFilePreviewUrl(id: id, fileId: f.id) : api.getAnnouncementFileDownloadUrl(id: id, fileId: f.id));
      if (context.mounted) await openExternal(context, url.url);
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final detail = ref.watch(_announcementProvider(id));
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(
        title: const Text('Annonce'),
        actions: [if (detail.value case final d?) _AnnouncementMenu(d: d, onChanged: () => ref.invalidate(_announcementProvider(id)))],
      ),
      body: AsyncView(
        value: detail,
        onRetry: () => ref.invalidate(_announcementProvider(id)),
        builder: (d) {
          final a = d.announcement;
          final badge = roleBadge(a.authorRole.json as String);
          return ListView(
            padding: const EdgeInsets.only(bottom: Space.s7),
            children: [
              Container(
                color: t.surface,
                padding: const EdgeInsets.all(Space.s4),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [
                    PersonAvatar(name: a.authorName, size: 44),
                    const SizedBox(width: Space.s3),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(a.authorName + (badge != null ? ' · $badge' : ''), style: Theme.of(context).textTheme.titleMedium),
                        Text('${_categories[a.category]} · ${formatRelative(a.createdAt)}${a.editedAt != null ? ' · modifiée' : ''}', style: Theme.of(context).textTheme.bodySmall),
                      ]),
                    ),
                  ]),
                  const SizedBox(height: Space.s4),
                  if (a.isImportant)
                    Padding(
                      padding: const EdgeInsets.only(bottom: Space.s2),
                      child: Text('Important', style: TextStyle(color: t.danger, fontWeight: FontWeight.w700)),
                    ),
                  Text(a.title, style: Theme.of(context).textTheme.headlineSmall),
                  const SizedBox(height: Space.s2),
                  Text('Pour : ${a.targets.join(', ')}', style: TextStyle(color: t.textSecondary)),
                  const SizedBox(height: Space.s4),
                  MarkdownView(d.body),
                  if (d.attachments.isNotEmpty) ...[
                    const SizedBox(height: Space.s4),
                    Text('Pièces jointes', style: Theme.of(context).textTheme.titleSmall),
                    const SizedBox(height: Space.s2),
                    for (final f in d.attachments)
                      Card(
                        child: ListTile(
                          leading: Icon(Icons.attach_file, color: t.accent),
                          title: Text(f.name, maxLines: 1, overflow: TextOverflow.ellipsis),
                          subtitle: Text('${formatBytes(f.sizeBytes)}${f.pageCount != null ? ' · ${f.pageCount} pages' : ''}'),
                          trailing: Icon(f.previewable ? Icons.visibility_outlined : Icons.download_outlined),
                          onTap: () => _openFile(context, ref, f),
                        ),
                      ),
                  ],
                ]),
              ),
              const SizedBox(height: Space.s2),
              CommentsSection(
                module: 'Announcements',
                type: 'Annonce',
                id: a.id,
                closedText: d.commentsEnabled ? "Vous ne pouvez pas commenter cette annonce." : "Les commentaires sont fermés pour cette annonce.",
              ),
            ],
          );
        },
      ),
    );
  }
}
