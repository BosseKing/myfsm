import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/markdown_view.dart';
import '../comments/comments_section.dart';

/// Espace de cours activé pour mon compte (CLASSROOM_ENABLED, classe pilote) : comme le web, « showNav ».
final classroomEnabledProvider = FutureProvider<bool>((ref) async {
  try {
    return (await guard(ref.read(apiProvider).classroom.getClassroomMe())).showNav;
  } catch (_) {
    return false;
  }
});

final _coursesProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).classroom.listCourses()));

String _due(DateTime d) => DateFormat("EEE d MMM 'à' HH:mm", 'fr_FR').format(d.toLocal());

const _statusLabels = {
  SubmissionStatus.aRendre: 'À rendre',
  SubmissionStatus.rendu: 'Rendu',
  SubmissionStatus.renduEnRetard: 'Rendu en retard',
  SubmissionStatus.nonRendu: 'Non rendu',
  SubmissionStatus.note: 'Noté',
};

/// Mes cours (actifs, puis archivés).
class CoursesPage extends ConsumerWidget {
  const CoursesPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final courses = ref.watch(_coursesProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('Cours')),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(_coursesProvider.future),
        child: AsyncView(
          value: courses,
          onRetry: () => ref.invalidate(_coursesProvider),
          builder: (l) => l.active.isEmpty && l.archived.isEmpty
              ? ListView(children: const [
                  EmptyState(icon: Icons.school_outlined, title: 'Aucun cours', text: 'Les cours de votre classe apparaissent ici dès que vos enseignants les ouvrent.'),
                ])
              : ListView(
                  padding: const EdgeInsets.all(Space.s4),
                  children: [
                    for (final c in l.active) Padding(padding: const EdgeInsets.only(bottom: Space.s3), child: _CourseCard(c)),
                    if (l.archived.isNotEmpty) ...[
                      Padding(padding: const EdgeInsets.symmetric(vertical: Space.s3), child: Text('Archivés', style: Theme.of(context).textTheme.titleMedium)),
                      for (final c in l.archived) Padding(padding: const EdgeInsets.only(bottom: Space.s3), child: _CourseCard(c)),
                    ],
                  ],
                ),
        ),
      ),
    );
  }
}

class _CourseCard extends StatelessWidget {
  const _CourseCard(this.c);
  final CourseSummary c;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return AppCard(
      onTap: () => context.push('/cours/${c.id}'),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Container(width: 44, height: 44, color: t.violetSoft, child: Icon(Icons.school_outlined, color: t.violetInk)),
        const SizedBox(width: Space.s3),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(c.title, style: Theme.of(context).textTheme.titleMedium),
            Text('${c.subjectName} · ${c.semester.json} ${c.academicYear}', style: Theme.of(context).textTheme.bodySmall),
            if (c.teachers.isNotEmpty) Text(c.teachers.join(', '), style: Theme.of(context).textTheme.bodySmall),
          ]),
        ),
        if (c.toDo > 0)
          Container(
            padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
            decoration: BoxDecoration(color: t.sunSoft, borderRadius: BorderRadius.circular(Radii.pill)),
            child: Text('${c.toDo} à rendre', style: TextStyle(color: t.sunInk, fontWeight: FontWeight.w700, fontSize: 12)),
          ),
      ]),
    );
  }
}

final _courseProvider = FutureProvider.autoDispose.family<CourseDetail, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCourse(id: id)));
final _courseFeedProvider = FutureProvider.autoDispose.family<List<CoursePostDto>, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCourseFeed(id: id)));
final _chaptersProvider = FutureProvider.autoDispose.family<List<ChapterDto>, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCourseChapters(id: id)));
final _assignmentsProvider = FutureProvider.autoDispose.family<List<AssignmentSummary>, String>((ref, id) => guard(ref.read(apiProvider).classroom.listAssignments(id: id)));

/// Ouvre un fichier du cours (adresse signée par le serveur).
Future<void> openCourseFile(BuildContext context, WidgetRef ref, CourseFileDto f) async {
  try {
    final u = await guard(ref.read(apiProvider).classroom.getCourseFileUrl(id: f.id, download: !f.previewable));
    if (context.mounted) await openExternal(context, u.url);
  } catch (e) {
    if (context.mounted) showToast(context, e.toString());
  }
}

/// Un cours : fil (messages des enseignants et commentaires), contenus par chapitre, devoirs.
class CoursePage extends ConsumerWidget {
  const CoursePage({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final course = ref.watch(_courseProvider(id));
    return DefaultTabController(
      length: 3,
      child: Scaffold(
        appBar: AppBar(
          title: Text(course.value?.summary.title ?? 'Cours'),
          bottom: const TabBar(tabs: [Tab(text: 'Fil'), Tab(text: 'Contenus'), Tab(text: 'Devoirs')]),
        ),
        body: AsyncView(
          value: course,
          onRetry: () => ref.invalidate(_courseProvider(id)),
          builder: (c) => TabBarView(children: [_Feed(id), _Chapters(id), _Assignments(id)]),
        ),
      ),
    );
  }
}

class _Feed extends ConsumerWidget {
  const _Feed(this.id);
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) => AsyncView(
        value: ref.watch(_courseFeedProvider(id)),
        onRetry: () => ref.invalidate(_courseFeedProvider(id)),
        builder: (posts) => posts.isEmpty
            ? ListView(children: const [EmptyState(icon: Icons.forum_outlined, title: 'Aucun message pour le moment')])
            : ListView(
                padding: const EdgeInsets.only(bottom: Space.s7),
                children: [
                  for (final p in posts) ...[
                    Container(
                      color: context.tokens.surface,
                      padding: const EdgeInsets.all(Space.s4),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Row(children: [
                          PersonAvatar(name: p.author.name, size: 36),
                          const SizedBox(width: Space.s3),
                          Expanded(
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text(p.author.name, style: Theme.of(context).textTheme.titleMedium),
                              Text(formatRelative(p.createdAt), style: Theme.of(context).textTheme.bodySmall),
                            ]),
                          ),
                        ]),
                        const SizedBox(height: Space.s3),
                        MarkdownView(p.body),
                      ]),
                    ),
                    CommentsSection(module: 'Classroom', type: 'Post', id: p.id, closedText: 'Les commentaires sont fermés.'),
                    const SizedBox(height: Space.s3),
                  ],
                ],
              ),
      );
}

class _Chapters extends ConsumerWidget {
  const _Chapters(this.id);
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = context.tokens;
    return AsyncView(
      value: ref.watch(_chaptersProvider(id)),
      onRetry: () => ref.invalidate(_chaptersProvider(id)),
      builder: (chapters) => chapters.isEmpty
          ? ListView(children: const [EmptyState(icon: Icons.folder_open_outlined, title: 'Aucun contenu pour le moment')])
          : ListView(
              padding: const EdgeInsets.all(Space.s4),
              children: [
                for (final ch in chapters) ...[
                  Padding(padding: const EdgeInsets.only(top: Space.s3, bottom: Space.s2), child: Text(ch.title, style: Theme.of(context).textTheme.titleMedium)),
                  for (final m in ch.materials)
                    Card(
                      child: ListTile(
                        leading: Icon(
                          switch (m.kind) { MaterialKind.lien => Icons.link, MaterialKind.texte => Icons.notes, _ => Icons.insert_drive_file_outlined },
                          color: t.accent,
                        ),
                        title: Text(m.title),
                        subtitle: m.kind == MaterialKind.texte && m.body != null ? Text(m.body!, maxLines: 3, overflow: TextOverflow.ellipsis) : (m.file != null ? Text(formatBytes(m.file!.sizeBytes)) : null),
                        onTap: switch (m.kind) {
                          MaterialKind.lien when m.url != null => () => openExternal(context, m.url!),
                          MaterialKind.fichier when m.file != null => () => openCourseFile(context, ref, m.file!),
                          _ => null,
                        },
                      ),
                    ),
                ],
              ],
            ),
    );
  }
}

class _Assignments extends ConsumerWidget {
  const _Assignments(this.id);
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = context.tokens;
    return AsyncView(
      value: ref.watch(_assignmentsProvider(id)),
      onRetry: () => ref.invalidate(_assignmentsProvider(id)),
      builder: (list) => list.isEmpty
          ? ListView(children: const [EmptyState(icon: Icons.assignment_outlined, title: 'Aucun devoir')])
          : ListView(
              padding: const EdgeInsets.all(Space.s4),
              children: [
                for (final a in list)
                  Card(
                    child: ListTile(
                      leading: Icon(Icons.assignment_outlined, color: t.coral),
                      title: Text(a.title, style: const TextStyle(fontWeight: FontWeight.w600)),
                      subtitle: Text('À rendre le ${_due(a.myDueAt)}${a.myStatus != null ? ' · ${_statusLabels[a.myStatus]}' : ''}'),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => context.push('/cours/$id/devoirs/${a.id}'),
                    ),
                  ),
              ],
            ),
    );
  }
}

final _assignmentProvider = FutureProvider.autoDispose.family<AssignmentDetail, String>((ref, id) => guard(ref.read(apiProvider).classroom.getAssignment(id: id)));
final _mySubmissionProvider = FutureProvider.autoDispose.family<MySubmission, String>((ref, id) => guard(ref.read(apiProvider).classroom.getMySubmission(id: id)));

/// Un devoir : consigne, pièces jointes, date limite, mon rendu et ma note. Le dépôt se fait sur le site.
class AssignmentPage extends ConsumerWidget {
  const AssignmentPage({super.key, required this.courseId, required this.id});
  final String courseId, id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final detail = ref.watch(_assignmentProvider(id));
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(title: const Text('Devoir')),
      body: AsyncView(
        value: detail,
        onRetry: () => ref.invalidate(_assignmentProvider(id)),
        builder: (d) {
          final mine = d.isTeacher ? null : ref.watch(_mySubmissionProvider(id)).value;
          return ListView(
            padding: const EdgeInsets.all(Space.s4),
            children: [
              Text(d.summary.title, style: Theme.of(context).textTheme.headlineSmall),
              const SizedBox(height: Space.s1),
              Text('${d.summary.courseTitle} · ${d.summary.maxPoints.toStringAsFixed(0)} points', style: TextStyle(color: t.textSecondary)),
              const SizedBox(height: Space.s3),
              Container(
                padding: const EdgeInsets.all(Space.s3),
                color: t.sunSoft,
                child: Text('À rendre le ${_due(d.summary.myDueAt)}', style: TextStyle(color: t.sunInk, fontWeight: FontWeight.w700)),
              ),
              const SizedBox(height: Space.s4),
              MarkdownView(d.statement),
              for (final f in d.attachments)
                Card(
                  child: ListTile(
                    leading: Icon(Icons.attach_file, color: t.accent),
                    title: Text(f.name),
                    subtitle: Text(formatBytes(f.sizeBytes)),
                    onTap: () => openCourseFile(context, ref, f),
                  ),
                ),
              if (mine != null) ...[
                const SizedBox(height: Space.s4),
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(Space.s4),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text('Mon rendu · ${_statusLabels[mine.status]}', style: Theme.of(context).textTheme.titleMedium),
                      if (mine.versions.isNotEmpty)
                        Text('Dernier dépôt ${formatRelative(mine.versions.last.submittedAt)} (${mine.versions.length} version${mine.versions.length > 1 ? 's' : ''})',
                            style: Theme.of(context).textTheme.bodySmall),
                      if (mine.grade?.publishedAt != null && mine.grade!.points != null) ...[
                        const SizedBox(height: Space.s2),
                        Text('Note : ${mine.grade!.points!.toStringAsFixed(1)} / ${mine.grade!.maxPoints.toStringAsFixed(0)}',
                            style: TextStyle(color: t.mintInk, fontWeight: FontWeight.w700, fontSize: FontSizes.lg)),
                        if (mine.grade!.comment != null) Text(mine.grade!.comment!),
                      ],
                      if (mine.canSubmit) ...[
                        const SizedBox(height: Space.s3),
                        FilledButton.icon(
                          onPressed: () => openExternal(context, webUrl('/cours/$courseId/devoirs/$id').toString()),
                          icon: const Icon(Icons.open_in_new, size: 18),
                          label: const Text('Déposer sur le site'),
                        ),
                      ],
                    ]),
                  ),
                ),
              ],
            ],
          );
        },
      ),
    );
  }
}
