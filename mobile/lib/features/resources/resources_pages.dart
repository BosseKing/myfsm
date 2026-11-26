import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../home/feed_cards.dart' show levelLabel;
import '../shell/app_bar.dart';

const typeLabels = {
  ResourceType.cours: 'Cours',
  ResourceType.resume: 'Résumé',
  ResourceType.td: 'TD',
  ResourceType.tp: 'TP',
  ResourceType.examen: 'Examen',
  ResourceType.corrige: 'Corrigé',
  ResourceType.autre: 'Autre',
};

final _catalogProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).resources.getResourceCatalog()));

/// Ressources de ma filière et de mon niveau, par matière (celles de mon emploi du temps en premier).
class ResourcesHomePage extends ConsumerWidget {
  const ResourcesHomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final catalog = ref.watch(_catalogProvider);
    final t = context.tokens;
    return Scaffold(
      appBar: const MainAppBar(title: 'Ressources'),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(_catalogProvider.future),
        child: AsyncView(
          value: catalog,
          onRetry: () => ref.invalidate(_catalogProvider),
          builder: (c) {
            final subjects = [...c.subjects]..sort((a, b) {
                if (a.inTimetable != b.inTimetable) return a.inTimetable ? -1 : 1;
                return a.name.compareTo(b.name);
              });
            return ListView(
              padding: const EdgeInsets.only(bottom: Space.s7),
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2),
                  child: Text('${c.program} · ${levelLabel(c.level)}', style: Theme.of(context).textTheme.titleLarge),
                ),
                if (subjects.isEmpty)
                  const EmptyState(icon: Icons.menu_book_outlined, title: 'Aucune matière', text: 'Les matières apparaissent avec votre emploi du temps.')
                else
                  for (final s in subjects)
                    Material(
                      color: t.surface,
                      child: ListTile(
                        shape: Border(bottom: BorderSide(color: t.border)),
                        leading: CircleAvatar(backgroundColor: t.mintSoft, child: Icon(Icons.menu_book_outlined, color: t.mintInk, size: 20)),
                        title: Text(s.name, style: const TextStyle(fontWeight: FontWeight.w600)),
                        subtitle: Text('${s.resourceCount} ressource${s.resourceCount > 1 ? 's' : ''}${s.inTimetable ? ' · dans votre emploi du temps' : ''}'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => context.push('/ressources/matiere/${Uri.encodeComponent(s.key)}?filiere=${c.program}&niveau=${c.level}&nom=${Uri.encodeComponent(s.name)}'),
                      ),
                    ),
                if (c.canDeposit)
                  Padding(
                    padding: const EdgeInsets.all(Space.s4),
                    child: FilledButton.icon(
                      onPressed: () => context.push('/ressources/deposer'),
                      icon: const Icon(Icons.upload_file_outlined),
                      label: const Text('Déposer une ressource'),
                    ),
                  ),
              ],
            );
          },
        ),
      ),
    );
  }
}

typedef _SubjectKey = ({String subject, String? program, int? level, ResourceType? type});

final _subjectProvider = FutureProvider.autoDispose.family<ResourcePage, _SubjectKey>((ref, k) =>
    guard(ref.read(apiProvider).resources.searchResources(subject: k.subject, program: k.program, level: k.level, type: k.type)));

/// Ressources d'une matière, filtrables par type.
class SubjectPage extends ConsumerStatefulWidget {
  const SubjectPage({super.key, required this.subject, this.program, this.level, this.name});
  final String subject;
  final String? program, name;
  final int? level;

  @override
  ConsumerState<SubjectPage> createState() => _SubjectPageState();
}

class _SubjectPageState extends ConsumerState<SubjectPage> {
  ResourceType? _type;

  @override
  Widget build(BuildContext context) {
    final key = (subject: widget.subject, program: widget.program, level: widget.level, type: _type);
    final page = ref.watch(_subjectProvider(key));
    return Scaffold(
      appBar: AppBar(title: Text(widget.name ?? page.value?.items.firstOrNull?.subjectName ?? 'Matière')),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () => context.push(Uri(path: '/ressources/deposer', queryParameters: {
          'matiere': widget.subject,
          if (widget.program != null) 'filiere': widget.program!,
          if (widget.level != null) 'niveau': '${widget.level}',
        }).toString()),
        icon: const Icon(Icons.upload_file_outlined),
        label: const Text('Déposer'),
      ),
      body: Column(children: [
        SizedBox(
          height: 52,
          child: ListView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2),
            children: [
              ChoiceChip(label: const Text('Tout'), selected: _type == null, onSelected: (_) => setState(() => _type = null)),
              for (final e in typeLabels.entries) ...[
                const SizedBox(width: Space.s2),
                ChoiceChip(label: Text(e.value), selected: _type == e.key, onSelected: (_) => setState(() => _type = e.key)),
              ],
            ],
          ),
        ),
        Expanded(
          child: AsyncView(
            value: page,
            onRetry: () => ref.invalidate(_subjectProvider(key)),
            builder: (p) => p.items.isEmpty
                ? ListView(children: const [EmptyState(icon: Icons.inventory_2_outlined, title: 'Aucune ressource pour le moment')])
                : ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [for (final r in p.items) ResourceRow(r)]),
          ),
        ),
      ]),
    );
  }
}

class ResourceRow extends StatelessWidget {
  const ResourceRow(this.r, {super.key});
  final ResourceListItem r;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final meta = [
      typeLabels[r.type] ?? '',
      if (r.examYear != null) '${r.examYear}',
      r.uploaderIsTeacher ? '${r.uploader} · Enseignant' : r.uploader,
      formatRelative(r.createdAt),
    ].join(' · ');
    return Material(
      color: t.surface,
      child: ListTile(
        shape: Border(bottom: BorderSide(color: t.border)),
        leading: CircleAvatar(backgroundColor: t.accentSoft, child: Icon(Icons.description_outlined, color: t.accent, size: 20)),
        title: Text(r.title, style: const TextStyle(fontWeight: FontWeight.w600)),
        subtitle: Text(meta, maxLines: 2, overflow: TextOverflow.ellipsis),
        onTap: () => context.push('/ressources/${r.id}'),
      ),
    );
  }
}

final _resourceProvider = FutureProvider.autoDispose.family<ResourceDetail, String>((ref, id) => guard(ref.read(apiProvider).resources.getResource(id: id)));

/// Une ressource : titre, matière, type, auteur, description ; ouvrir (aperçu) ou télécharger.
class ResourceDetailPage extends ConsumerWidget {
  const ResourceDetailPage({super.key, required this.id});
  final String id;

  Future<void> _open(BuildContext context, WidgetRef ref, ResourceDetail d, {required bool download}) async {
    try {
      final api = ref.read(apiProvider).resources;
      final f = await guard(download || !d.resource.previewable ? api.getResourceDownloadUrl(id: d.resource.id) : api.getResourcePreviewUrl(id: d.resource.id));
      if (context.mounted) await openExternal(context, f.url);
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final detail = ref.watch(_resourceProvider(id));
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(title: const Text('Ressource')),
      body: AsyncView(
        value: detail,
        onRetry: () => ref.invalidate(_resourceProvider(id)),
        builder: (d) {
          final r = d.resource;
          return ListView(
            padding: const EdgeInsets.all(Space.s4),
            children: [
              Text(r.title, style: Theme.of(context).textTheme.headlineSmall),
              const SizedBox(height: Space.s2),
              Text('${r.subjectName} · ${typeLabels[r.type]} · ${r.program} ${levelLabel(r.level)}', style: TextStyle(color: t.textSecondary)),
              const SizedBox(height: Space.s4),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(Space.s4),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    _Line(Icons.person_outline, d.anonymous ? 'Déposée anonymement' : (r.uploaderIsTeacher ? '${r.uploader} · Enseignant' : r.uploader)),
                    _Line(Icons.schedule, 'Déposée ${formatRelative(r.createdAt)}'),
                    _Line(Icons.insert_drive_file_outlined, '${formatBytes(r.fileSize)}${r.pageCount != null ? ' · ${r.pageCount} pages' : ''}'),
                    _Line(Icons.download_outlined, '${r.downloadCount} téléchargement${r.downloadCount > 1 ? 's' : ''}'),
                  ]),
                ),
              ),
              if (d.description != null && d.description!.isNotEmpty) ...[
                const SizedBox(height: Space.s4),
                Text(d.description!),
              ],
              const SizedBox(height: Space.s5),
              if (r.previewable)
                FilledButton.icon(onPressed: () => _open(context, ref, d, download: false), icon: const Icon(Icons.visibility_outlined), label: const Text('Ouvrir')),
              const SizedBox(height: Space.s3),
              OutlinedButton.icon(onPressed: () => _open(context, ref, d, download: true), icon: const Icon(Icons.download_outlined), label: const Text('Télécharger')),
            ],
          );
        },
      ),
    );
  }
}

class _Line extends StatelessWidget {
  const _Line(this.icon, this.text);
  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 3),
        child: Row(children: [
          Icon(icon, size: 18, color: context.tokens.textSecondary),
          const SizedBox(width: Space.s2),
          Expanded(child: Text(text)),
        ]),
      );
}
