import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/markdown_view.dart';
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
      appBar: AppBar(title: const Text('Annonce')),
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
