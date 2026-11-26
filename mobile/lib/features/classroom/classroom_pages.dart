import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/upload.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../../core/widgets/markdown_view.dart';
import '../../core/widgets/report_sheet.dart' show confirmAction;
import '../auth/group_picker.dart' show groupTreeProvider;
import '../comments/comments_section.dart';

/// Espace de cours activé pour mon compte (CLASSROOM_ENABLED, classe pilote) : comme le web, « showNav ».
final classroomEnabledProvider = FutureProvider<bool>((ref) async {
  try {
    return (await guard(ref.read(apiProvider).classroom.getClassroomMe())).showNav;
  } catch (_) {
    return false;
  }
});
final classroomMeProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).classroom.getClassroomMe()));
final coursesProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).classroom.listCourses()));
final courseProvider = FutureProvider.autoDispose.family<CourseDetail, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCourse(id: id)));
final _feedProvider = FutureProvider.autoDispose.family<List<CoursePostDto>, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCourseFeed(id: id)));
final _chaptersProvider = FutureProvider.autoDispose.family<List<ChapterDto>, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCourseChapters(id: id)));
final courseAssignmentsProvider = FutureProvider.autoDispose.family<List<AssignmentSummary>, String>((ref, id) => guard(ref.read(apiProvider).classroom.listAssignments(id: id)));
final _peopleProvider = FutureProvider.autoDispose.family<CoursePeople, String>((ref, id) => guard(ref.read(apiProvider).classroom.getCoursePeople(id: id)));
final todoProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).classroom.getCourseToDo()));

/// Heure de Tunis (UTC+1, sans heure d'été), comme le site.
DateTime tunis(DateTime d) => d.toUtc().add(const Duration(hours: 1));
String formatDue(DateTime d) => DateFormat("EEE d MMM, HH:mm", 'fr_FR').format(tunis(d));
String formatExact(DateTime d) => DateFormat('dd/MM/yyyy HH:mm:ss', 'fr_FR').format(tunis(d));

/// « dans 3 j », « dans 5 h », « date limite dépassée ».
String dueIn(DateTime d) {
  final ms = d.difference(DateTime.now()).inMilliseconds;
  if (ms <= 0) return 'date limite dépassée';
  final hours = ms ~/ 3600000;
  if (hours < 1) return 'dans ${(ms / 60000).round().clamp(1, 59)} min';
  if (hours < 48) return 'dans $hours h';
  return 'dans ${(hours / 24).round()} j';
}

String points(double? v) => v == null ? '—' : NumberFormat('#,##0.##', 'fr_FR').format(v);

const statusLabels = {
  SubmissionStatus.aRendre: 'À rendre',
  SubmissionStatus.rendu: 'Rendu',
  SubmissionStatus.renduEnRetard: 'Rendu en retard',
  SubmissionStatus.nonRendu: 'Non rendu',
  SubmissionStatus.note: 'Noté',
};

/// Pastille de statut (couleurs à rôle fixe du design system).
class StatusBadge extends StatelessWidget {
  const StatusBadge(this.status, {super.key});
  final SubmissionStatus? status;

  @override
  Widget build(BuildContext context) {
    final s = status;
    if (s == null) return const SizedBox.shrink();
    final t = context.tokens;
    final (bg, fg) = switch (s) {
      SubmissionStatus.rendu => (t.mintSoft, t.mintInk),
      SubmissionStatus.renduEnRetard => (t.sunSoft, t.sunInk),
      SubmissionStatus.nonRendu => (t.dangerSoft, t.danger),
      SubmissionStatus.note => (t.accentSoft, t.accent),
      _ => (t.bgSubtle, t.textSecondary),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
      decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(Radii.pill)),
      child: Text(statusLabels[s] ?? '', style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: fg)),
    );
  }
}

/// Ouvre un fichier du cours (aperçu ou téléchargement) avec une adresse signée de 5 minutes.
Future<void> openCourseFile(BuildContext context, WidgetRef ref, String id, {bool download = false}) async {
  try {
    final f = await guard(ref.read(apiProvider).classroom.getCourseFileUrl(id: id, download: download));
    if (context.mounted) await openExternal(context, f.url);
  } catch (e) {
    if (context.mounted) showToast(context, e.toString());
  }
}

/// Envoi d'un fichier du cours (ou de photos assemblées en un PDF), avec la session de l'appli.
Future<CourseFileDto> uploadCourseFiles(WidgetRef ref, String courseId, FilePurpose purpose, List<LocalFile> files, {void Function(double)? onProgress}) async =>
    CourseFileDto.fromJson(await uploadFiles(ref.read(dioProvider), '/api/classroom/courses/$courseId/files?purpose=${purpose.json}', files, field: 'files', onProgress: onProgress));

/// Un fichier du cours : nom, type, taille ; un appui l'ouvre ; croix pour le retirer (formulaire).
class FileRow extends ConsumerWidget {
  const FileRow(this.file, {super.key, this.onRemove, this.showHash = false});
  final CourseFileDto file;
  final VoidCallback? onRemove;
  final bool showHash;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final f = file;
    return ListTile(
      contentPadding: EdgeInsets.zero,
      dense: true,
      leading: const Icon(Icons.insert_drive_file_outlined),
      title: Text(f.name, maxLines: 1, overflow: TextOverflow.ellipsis),
      subtitle: Text([(f.kind.json as String? ?? '').toUpperCase(), formatBytes(f.sizeBytes), if (showHash) 'SHA-256 ${f.sha256.substring(0, 12)}…'].join(' · ')),
      trailing: onRemove != null
          ? IconButton(tooltip: 'Retirer', icon: const Icon(Icons.close), onPressed: onRemove)
          : IconButton(tooltip: 'Télécharger', icon: const Icon(Icons.download_outlined), onPressed: () => openCourseFile(context, ref, f.id, download: true)),
      onTap: () => openCourseFile(context, ref, f.id, download: !f.previewable),
    );
  }
}

/// Bouton d'envoi d'un fichier du cours : un document, ou des photos (assemblées en un PDF).
class FileUploader extends ConsumerStatefulWidget {
  const FileUploader({super.key, required this.courseId, required this.purpose, required this.onUploaded, this.label = 'Ajouter un fichier', this.disabled = false});
  final String courseId;
  final FilePurpose purpose;
  final String label;
  final bool disabled;
  final ValueChanged<CourseFileDto> onUploaded;

  @override
  ConsumerState<FileUploader> createState() => _FileUploaderState();
}

class _FileUploaderState extends ConsumerState<FileUploader> {
  double? _progress;

  Future<void> _pick(bool photos) async {
    List<LocalFile> files;
    try {
      files = photos ? await pickPhotos(limit: 20) : [?await pickDocument()];
    } catch (_) {
      if (mounted) showToast(context, 'Impossible d\'ouvrir les fichiers : autorisez l\'accès dans les réglages du téléphone.');
      return;
    }
    if (files.isEmpty || !mounted) return;
    setState(() => _progress = 0);
    try {
      final f = await uploadCourseFiles(ref, widget.courseId, widget.purpose, files, onProgress: (p) {
        if (mounted) setState(() => _progress = p);
      });
      widget.onUploaded(f);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _progress = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_progress != null) {
      return Padding(padding: const EdgeInsets.symmetric(vertical: Space.s2), child: LinearProgressIndicator(value: _progress! < 1 ? _progress : null));
    }
    return Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
      OutlinedButton.icon(onPressed: widget.disabled ? null : () => _pick(false), icon: const Icon(Icons.attach_file, size: 18), label: Text(widget.label)),
      OutlinedButton.icon(onPressed: widget.disabled ? null : () => _pick(true), icon: const Icon(Icons.photo_camera_outlined, size: 18), label: const Text('Photos (en un PDF)')),
    ]);
  }
}

// ---------------------------------------------------------------- Mes cours

/// Mes cours (comme le site) : actifs, archivés, anciens ; « À rendre », code d'accès, nouveau cours.
class CoursesPage extends ConsumerWidget {
  const CoursesPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final me = ref.watch(classroomMeProvider).value;
    final courses = ref.watch(coursesProvider);
    final student = user.role == UserRole.etudiant || user.role == UserRole.delegue;
    final text = Theme.of(context).textTheme;
    if (me != null && !me.enabled) {
      return Scaffold(appBar: AppBar(title: const Text('Mes cours')), body: const EmptyState(icon: Icons.school_outlined, title: 'Les cours ne sont pas encore ouverts'));
    }
    return Scaffold(
      appBar: AppBar(
        title: const Text('Mes cours'),
        actions: [if (student) TextButton.icon(onPressed: () => context.push('/cours/a-rendre'), icon: const Icon(Icons.schedule, size: 18), label: const Text('À rendre'))],
      ),
      floatingActionButton: me?.canCreate == true
          ? FloatingActionButton.extended(onPressed: () => context.push('/cours/nouveau'), icon: const Icon(Icons.add), label: const Text('Nouveau cours'))
          : null,
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(coursesProvider.future),
        child: AsyncView(
          value: courses,
          onRetry: () => ref.invalidate(coursesProvider),
          builder: (c) => ListView(padding: const EdgeInsets.only(bottom: 96), children: [
            if (student) const _JoinWithCode(),
            if (c.active.isEmpty)
              EmptyState(
                icon: Icons.school_outlined,
                title: 'Aucun cours pour le moment',
                text: student
                    ? 'Les cours de vos enseignants apparaîtront ici automatiquement. Un code d\'accès ? Saisissez-le ci-dessus.'
                    : me?.canCreate == true
                        ? 'Créez votre premier cours : vos classes y seront inscrites automatiquement.'
                        : 'Pendant la phase pilote, l\'administration autorise les enseignants à créer des cours.',
              )
            else
              for (final x in c.active) _CourseCard(x),
            if (c.archived.isNotEmpty) ...[
              Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s5, Space.s4, Space.s2), child: Text('Cours archivés', style: text.titleMedium)),
              for (final x in c.archived) _CourseCard(x),
            ],
            if (c.former.isNotEmpty) ...[
              Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s5, Space.s4, 0), child: Text('Anciens cours', style: text.titleMedium)),
              Padding(
                padding: const EdgeInsets.fromLTRB(Space.s4, 0, Space.s4, Space.s2),
                child: Text('Cours de votre ancienne classe : vos rendus et vos notes restent consultables.', style: text.bodySmall),
              ),
              for (final x in c.former) _CourseCard(x),
            ],
          ]),
        ),
      ),
    );
  }
}

/// Redoublant, autre classe : demande avec le code d'accès, validée par l'enseignant.
class _JoinWithCode extends ConsumerStatefulWidget {
  const _JoinWithCode();

  @override
  ConsumerState<_JoinWithCode> createState() => _JoinWithCodeState();
}

class _JoinWithCodeState extends ConsumerState<_JoinWithCode> {
  final _code = TextEditingController();
  bool _open = false, _busy = false;

  @override
  void dispose() {
    _code.dispose();
    super.dispose();
  }

  Future<void> _join() async {
    setState(() => _busy = true);
    try {
      final r = await guard(ref.read(apiProvider).classroom.joinCourse(body: JoinCourseRequest(code: _code.text.trim().toUpperCase())));
      if (!mounted) return;
      showToast(context, 'Demande envoyée pour « ${r.title} » : un enseignant va la valider.');
      setState(() {
        _open = false;
        _code.clear();
      });
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!_open) {
      return Align(
        alignment: Alignment.centerLeft,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.s2),
          child: TextButton.icon(onPressed: () => setState(() => _open = true), icon: const Icon(Icons.key_outlined, size: 18), label: const Text('J\'ai un code d\'accès')),
        ),
      );
    }
    return Card(
      margin: const EdgeInsets.all(Space.s4),
      child: Padding(
        padding: const EdgeInsets.all(Space.s4),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          TextField(
            controller: _code,
            maxLength: 9,
            textCapitalization: TextCapitalization.characters,
            autocorrect: false,
            onChanged: (_) => setState(() {}),
            decoration: const InputDecoration(
              labelText: 'Code d\'accès du cours',
              hintText: 'ABC2DEF',
              helperText: 'Pour un cours d\'une autre classe (redoublement, cours commun) : votre enseignant vous donne ce code et valide votre demande.',
              helperMaxLines: 3,
            ),
          ),
          Wrap(spacing: Space.s2, children: [
            FilledButton(onPressed: _busy || _code.text.trim().length < 7 ? null : _join, child: const Text('Envoyer la demande')),
            TextButton(onPressed: () => setState(() => _open = false), child: const Text('Annuler')),
          ]),
        ]),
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
    return Card(
      margin: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, 0),
      child: InkWell(
        onTap: () => context.push('/cours/${c.id}'),
        child: Padding(
          padding: const EdgeInsets.all(Space.s4),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(c.subjectName.toUpperCase(), style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, letterSpacing: .5, color: t.accent)),
            const SizedBox(height: Space.s1),
            Text(c.title, style: Theme.of(context).textTheme.titleMedium),
            Text('${c.program} ${c.level} · ${c.semester == Semester.s1 ? 'Semestre 1' : 'Semestre 2'} · ${c.teachers.join(', ')}', style: Theme.of(context).textTheme.bodySmall),
            if (c.toDo > 0) ...[
              const SizedBox(height: Space.s2),
              Text('${c.toDo} devoir${c.toDo > 1 ? 's' : ''} à rendre', style: TextStyle(color: t.sunInk, fontWeight: FontWeight.w600)),
            ],
          ]),
        ),
      ),
    );
  }
}

/// Une ligne de devoir : titre, cours, date limite, statut (étudiant) ou rendus à corriger (enseignant).
class AssignmentRow extends StatelessWidget {
  const AssignmentRow(this.a, {super.key, this.showCourse = false});
  final AssignmentSummary a;
  final bool showCourse;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Material(
      color: t.surface,
      child: ListTile(
        shape: Border(bottom: BorderSide(color: t.border)),
        leading: CircleAvatar(backgroundColor: t.accentSoft, child: Icon(Icons.assignment_outlined, color: t.accent, size: 20)),
        title: Text(a.title, style: const TextStyle(fontWeight: FontWeight.w600)),
        subtitle: Text([
          if (showCourse) a.courseTitle,
          'pour le ${formatDue(a.myDueAt)}',
          if (a.submitted != null) '${a.submitted}/${a.expected} rendus${(a.toGrade ?? 0) > 0 ? ' · ${a.toGrade} à corriger' : ''}',
        ].join(' · ')),
        trailing: StatusBadge(a.myStatus),
        onTap: () => context.push('/cours/${a.courseId}/devoirs/${a.id}'),
      ),
    );
  }
}

/// À rendre (étudiant), trié par date limite.
class ToDoPage extends ConsumerWidget {
  const ToDoPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final todo = ref.watch(todoProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('À rendre')),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(todoProvider.future),
        child: AsyncView(
          value: todo,
          onRetry: () => ref.invalidate(todoProvider),
          builder: (items) => items.isEmpty
              ? ListView(children: const [EmptyState(icon: Icons.check_circle_outline, title: 'Rien à rendre', text: 'Vous êtes à jour dans tous vos cours.')])
              : ListView(children: [
                  Padding(padding: const EdgeInsets.all(Space.s4), child: Text('Triés par date limite (heure de Tunis).', style: Theme.of(context).textTheme.bodySmall)),
                  for (final a in items) AssignmentRow(a, showCourse: true),
                ]),
        ),
      ),
    );
  }
}

// ---------------------------------------------------------------- Un cours

/// Un cours (comme le site) : Flux, Supports, Devoirs ; pour les enseignants : Participants, Paramètres.
class CoursePage extends ConsumerStatefulWidget {
  const CoursePage({super.key, required this.id, this.tab});
  final String id;
  final String? tab;

  @override
  ConsumerState<CoursePage> createState() => _CoursePageState();
}

class _CoursePageState extends ConsumerState<CoursePage> {
  late String? _tab = widget.tab;

  @override
  Widget build(BuildContext context) {
    final course = ref.watch(courseProvider(widget.id));
    final text = Theme.of(context).textTheme;
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(title: Text(course.value?.summary.title ?? 'Cours')),
      body: AsyncView(
        value: course,
        onRetry: () => ref.invalidate(courseProvider(widget.id)),
        builder: (c) {
          final s = c.summary;
          final former = s.myRole == 'Ancien';
          final tabs = former
              ? {'devoirs': 'Mes devoirs'}
              : {'flux': 'Flux', 'supports': 'Supports', 'devoirs': 'Devoirs', if (c.isTeacher) 'participants': 'Participants', if (c.isTeacher) 'parametres': 'Paramètres'};
          final tab = tabs.containsKey(_tab) ? _tab! : tabs.keys.first;
          return Column(children: [
            Container(
              width: double.infinity,
              color: t.surface,
              padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s3),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(s.subjectName.toUpperCase(), style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, letterSpacing: .5, color: t.accent)),
                Text(s.title, style: text.titleLarge),
                Text('${s.program} ${s.level} · ${s.semester == Semester.s1 ? 'Semestre 1' : 'Semestre 2'} · ${s.academicYear} · ${c.teacherList.map((x) => x.name).join(', ')}',
                    style: text.bodySmall),
                if (former)
                  const Padding(
                    padding: EdgeInsets.only(top: Space.s2),
                    child: NoticeBox('Vous n\'êtes plus inscrit à ce cours (changement de classe) : vos rendus et vos notes restent consultables en lecture seule.', success: false),
                  ),
                if (s.status == CourseStatus.archive)
                  const Padding(padding: EdgeInsets.only(top: Space.s2), child: NoticeBox('Cours archivé : lecture seule, aucun rendu possible.', success: false)),
              ]),
            ),
            SizedBox(
              height: 52,
              child: ListView(
                scrollDirection: Axis.horizontal,
                padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2),
                children: [
                  for (final e in tabs.entries) ...[
                    ChoiceChip(label: Text(e.value), selected: tab == e.key, onSelected: (_) => setState(() => _tab = e.key)),
                    const SizedBox(width: Space.s2),
                  ],
                ],
              ),
            ),
            Expanded(
              child: switch (tab) {
                'supports' => _Supports(c: c),
                'devoirs' => _Assignments(c: c),
                'participants' => _People(c: c),
                'parametres' => _Settings(c: c),
                _ => _Feed(c: c),
              },
            ),
          ]);
        },
      ),
    );
  }
}

class _Feed extends ConsumerStatefulWidget {
  const _Feed({required this.c});
  final CourseDetail c;

  @override
  ConsumerState<_Feed> createState() => _FeedState();
}

class _FeedState extends ConsumerState<_Feed> {
  final _body = TextEditingController();
  bool _busy = false;

  @override
  void dispose() {
    _body.dispose();
    super.dispose();
  }

  Future<void> _publish() async {
    setState(() => _busy = true);
    try {
      await guard(ref.read(apiProvider).classroom.createCoursePost(id: widget.c.summary.id, body: CoursePostRequest(body: _body.text.trim())));
      _body.clear();
      ref.invalidate(_feedProvider(widget.c.summary.id));
      if (mounted) showToast(context, 'Publié : les étudiants sont prévenus.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _edit(CoursePostDto p) async {
    final controller = TextEditingController(text: p.body);
    final value = await showDialog<String>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Modifier l\'annonce'),
        content: TextField(controller: controller, minLines: 3, maxLines: 10, maxLength: 5000),
        actions: [
          TextButton(onPressed: () => Navigator.pop(dialog), child: const Text('Annuler')),
          FilledButton(onPressed: () => Navigator.pop(dialog, controller.text.trim()), child: const Text('Enregistrer')),
        ],
      ),
    );
    controller.dispose();
    if (value == null || value.isEmpty) return;
    try {
      await guard(ref.read(apiProvider).classroom.updateCoursePost(id: p.id, body: CoursePostRequest(body: value)));
      ref.invalidate(_feedProvider(widget.c.summary.id));
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  Future<void> _delete(CoursePostDto p) async {
    if (!await confirmAction(context, 'Supprimer cette annonce ?', action: 'Supprimer', danger: true)) return;
    try {
      await guard(ref.read(apiProvider).classroom.deleteCoursePost(id: p.id));
      ref.invalidate(_feedProvider(widget.c.summary.id));
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = widget.c;
    final feed = ref.watch(_feedProvider(c.summary.id));
    final t = context.tokens;
    return RefreshIndicator(
      onRefresh: () => ref.refresh(_feedProvider(c.summary.id).future),
      child: ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
        if (c.canEdit)
          Card(
            margin: const EdgeInsets.all(Space.s4),
            child: Padding(
              padding: const EdgeInsets.all(Space.s3),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                TextField(
                  controller: _body,
                  minLines: 2,
                  maxLines: 8,
                  maxLength: 5000,
                  textCapitalization: TextCapitalization.sentences,
                  onChanged: (_) => setState(() {}),
                  decoration: const InputDecoration(labelText: 'Annonce aux étudiants du cours', hintText: 'Le TP de jeudi est déplacé en salle 102.'),
                ),
                Align(
                  alignment: Alignment.centerRight,
                  child: FilledButton(onPressed: _busy || _body.text.trim().isEmpty ? null : _publish, child: const Text('Publier')),
                ),
              ]),
            ),
          ),
        ...feed.when(
          loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 96))],
          error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
          data: (posts) => posts.isEmpty
              ? [
                  EmptyState(
                    icon: Icons.campaign_outlined,
                    title: 'Aucune annonce pour l\'instant',
                    text: c.isTeacher ? 'Vos annonces apparaîtront ici, avec les commentaires des étudiants.' : 'Les annonces de vos enseignants apparaîtront ici.',
                  ),
                ]
              : [
                  for (final p in posts)
                    Container(
                      margin: const EdgeInsets.only(bottom: Space.s2),
                      color: t.surface,
                      padding: const EdgeInsets.all(Space.s4),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                        Row(children: [
                          Expanded(
                            child: Text('${p.author.name} · Enseignant · ${formatRelative(p.createdAt)}${p.editedAt != null ? ' · modifiée' : ''}',
                                style: Theme.of(context).textTheme.bodySmall),
                          ),
                          if (p.canEdit)
                            PopupMenuButton<String>(
                              onSelected: (v) => v == 'edit' ? _edit(p) : _delete(p),
                              itemBuilder: (_) => [
                                const PopupMenuItem(value: 'edit', child: Text('Modifier')),
                                PopupMenuItem(value: 'delete', child: Text('Supprimer', style: TextStyle(color: t.danger))),
                              ],
                            ),
                        ]),
                        MarkdownView(p.body),
                        const SizedBox(height: Space.s2),
                        CommentsSection(module: 'Classroom', type: 'Post', id: p.id),
                      ]),
                    ),
                ],
        ),
      ]),
    );
  }
}

class _Supports extends ConsumerStatefulWidget {
  const _Supports({required this.c});
  final CourseDetail c;

  @override
  ConsumerState<_Supports> createState() => _SupportsState();
}

class _SupportsState extends ConsumerState<_Supports> {
  String get _id => widget.c.summary.id;

  Future<void> _call(Future<List<ChapterDto>> Function(ClassroomClient api) call, [String? done]) async {
    try {
      await guard(call(ref.read(apiProvider).classroom));
      ref.invalidate(_chaptersProvider(_id));
      if (mounted && done != null) showToast(context, done);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  Future<String?> _ask(String title, {String initial = '', String hint = ''}) async {
    final controller = TextEditingController(text: initial);
    final value = await showDialog<String>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: Text(title),
        content: TextField(controller: controller, autofocus: true, maxLength: 150, decoration: InputDecoration(hintText: hint)),
        actions: [
          TextButton(onPressed: () => Navigator.pop(dialog), child: const Text('Annuler')),
          FilledButton(onPressed: () => Navigator.pop(dialog, controller.text.trim()), child: const Text('OK')),
        ],
      ),
    );
    controller.dispose();
    return value == null || value.isEmpty ? null : value;
  }

  @override
  Widget build(BuildContext context) {
    final c = widget.c;
    final chapters = ref.watch(_chaptersProvider(_id));
    final t = context.tokens;
    return RefreshIndicator(
      onRefresh: () => ref.refresh(_chaptersProvider(_id).future),
      child: AsyncView(
        value: chapters,
        onRetry: () => ref.invalidate(_chaptersProvider(_id)),
        builder: (list) => ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
          if (list.isEmpty)
            EmptyState(
              icon: Icons.menu_book_outlined,
              title: 'Aucun support pour l\'instant',
              text: c.isTeacher ? 'Créez un chapitre, puis ajoutez des fichiers, des liens ou du texte.' : 'Les supports du cours apparaîtront ici, par chapitre.',
            ),
          for (var i = 0; i < list.length; i++)
            Card(
              margin: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, 0),
              child: Padding(
                padding: const EdgeInsets.all(Space.s3),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Row(children: [
                    Expanded(child: Text(list[i].title, style: Theme.of(context).textTheme.titleMedium)),
                    if (c.canEdit)
                      PopupMenuButton<String>(
                        onSelected: (v) async {
                          final ch = list[i];
                          final ids = [for (final x in list) x.id];
                          switch (v) {
                            case 'rename':
                              final name = await _ask('Renommer le chapitre', initial: ch.title);
                              if (name != null) await _call((api) => api.updateCourseChapter(id: ch.id, body: ChapterRequest(title: name)));
                            case 'up' || 'down':
                              ids.insert(i + (v == 'up' ? -1 : 1), ids.removeAt(i));
                              await _call((api) => api.reorderCourseChapters(id: _id, body: OrderRequest(ids: ids)));
                            case 'delete':
                              if (!await confirmAction(context, 'Supprimer « ${ch.title} » et ses supports ?', action: 'Supprimer', danger: true)) return;
                              await _call((api) => api.deleteCourseChapter(id: ch.id));
                          }
                        },
                        itemBuilder: (_) => [
                          const PopupMenuItem(value: 'rename', child: Text('Renommer')),
                          if (i > 0) const PopupMenuItem(value: 'up', child: Text('Monter')),
                          if (i < list.length - 1) const PopupMenuItem(value: 'down', child: Text('Descendre')),
                          PopupMenuItem(value: 'delete', child: Text('Supprimer le chapitre', style: TextStyle(color: t.danger))),
                        ],
                      ),
                  ]),
                  if (list[i].materials.isEmpty) Text('Aucun support dans ce chapitre.', style: Theme.of(context).textTheme.bodySmall),
                  for (final m in list[i].materials)
                    Padding(
                      padding: const EdgeInsets.only(top: Space.s2),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                        Row(children: [
                          Icon(m.kind == MaterialKind.lien ? Icons.link : m.kind == MaterialKind.texte ? Icons.notes : Icons.insert_drive_file_outlined, size: 18),
                          const SizedBox(width: Space.s2),
                          Expanded(child: Text(m.title, style: const TextStyle(fontWeight: FontWeight.w600))),
                          Text(formatRelative(m.createdAt), style: Theme.of(context).textTheme.bodySmall),
                          if (c.canEdit)
                            IconButton(
                              tooltip: 'Supprimer',
                              icon: const Icon(Icons.delete_outline, size: 20),
                              onPressed: () async {
                                if (!await confirmAction(context, 'Supprimer « ${m.title} » ?', action: 'Supprimer', danger: true)) return;
                                await _call((api) => api.deleteCourseMaterial(id: m.id));
                              },
                            ),
                        ]),
                        if (m.kind == MaterialKind.lien && m.url != null)
                          InkWell(onTap: () => openExternal(context, m.url!), child: Text(m.url!, style: TextStyle(color: t.accent), maxLines: 1, overflow: TextOverflow.ellipsis)),
                        if (m.body != null && m.body!.isNotEmpty) MarkdownView(m.body!),
                        if (m.file != null) FileRow(m.file!),
                      ]),
                    ),
                  if (c.canEdit)
                    Align(
                      alignment: Alignment.centerLeft,
                      child: TextButton.icon(
                        onPressed: () => showModalBottomSheet<void>(
                          context: context,
                          isScrollControlled: true,
                          showDragHandle: true,
                          builder: (_) => _MaterialForm(courseId: _id, chapterId: list[i].id, onDone: () => ref.invalidate(_chaptersProvider(_id))),
                        ),
                        icon: const Icon(Icons.add, size: 18),
                        label: const Text('Ajouter un support'),
                      ),
                    ),
                ]),
              ),
            ),
          if (c.canEdit)
            Padding(
              padding: const EdgeInsets.all(Space.s4),
              child: OutlinedButton.icon(
                onPressed: () async {
                  final title = await _ask('Nouveau chapitre', hint: 'Chapitre 2 — Les diodes');
                  if (title != null) await _call((api) => api.createCourseChapter(id: _id, body: ChapterRequest(title: title)));
                },
                icon: const Icon(Icons.add),
                label: const Text('Ajouter un chapitre'),
              ),
            ),
        ]),
      ),
    );
  }
}

class _MaterialForm extends ConsumerStatefulWidget {
  const _MaterialForm({required this.courseId, required this.chapterId, required this.onDone});
  final String courseId, chapterId;
  final VoidCallback onDone;

  @override
  ConsumerState<_MaterialForm> createState() => _MaterialFormState();
}

class _MaterialFormState extends ConsumerState<_MaterialForm> {
  MaterialKind _kind = MaterialKind.fichier;
  final _title = TextEditingController(), _body = TextEditingController(), _url = TextEditingController();
  CourseFileDto? _file;
  bool _busy = false;

  @override
  void dispose() {
    _title.dispose();
    _body.dispose();
    _url.dispose();
    super.dispose();
  }

  bool get _ready =>
      _title.text.trim().isNotEmpty &&
      switch (_kind) {
        MaterialKind.fichier => _file != null,
        MaterialKind.lien => _url.text.trim().isNotEmpty,
        _ => _body.text.trim().isNotEmpty,
      };

  Future<void> _save() async {
    setState(() => _busy = true);
    try {
      await guard(ref.read(apiProvider).classroom.createCourseMaterial(
            id: widget.courseId,
            body: MaterialRequest(
              chapterId: widget.chapterId,
              kind: _kind,
              title: _title.text.trim(),
              body: _body.text.trim().isEmpty ? null : _body.text.trim(),
              url: _kind == MaterialKind.lien ? _url.text.trim() : null,
              fileId: _kind == MaterialKind.fichier ? _file?.id : null,
            ),
          ));
      widget.onDone();
      if (!mounted) return;
      Navigator.pop(context);
      showToast(context, 'Support ajouté : les étudiants le voient dans le cours.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Padding(
        padding: EdgeInsets.fromLTRB(Space.s4, 0, Space.s4, Space.s4 + MediaQuery.viewInsetsOf(context).bottom),
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text('Ajouter un support', style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: Space.s3),
            SegmentedButton<MaterialKind>(
              segments: const [
                ButtonSegment(value: MaterialKind.fichier, label: Text('Fichier')),
                ButtonSegment(value: MaterialKind.lien, label: Text('Lien')),
                ButtonSegment(value: MaterialKind.texte, label: Text('Texte')),
              ],
              selected: {_kind},
              showSelectedIcon: false,
              onSelectionChanged: (s) => setState(() => _kind = s.first),
            ),
            const SizedBox(height: Space.s3),
            AppTextField(label: 'Titre', controller: _title, hint: 'Cours — chapitre 2 (diapositives)', onChanged: (_) => setState(() {})),
            const SizedBox(height: Space.s3),
            if (_kind == MaterialKind.fichier)
              _file != null
                  ? FileRow(_file!, onRemove: () => setState(() => _file = null))
                  : FileUploader(
                      courseId: widget.courseId,
                      purpose: FilePurpose.support,
                      label: 'Choisir un fichier',
                      onUploaded: (f) => setState(() {
                        _file = f;
                        if (_title.text.isEmpty) _title.text = f.name.replaceAll(RegExp(r'\.[a-zA-Z0-9]+$'), '');
                      }),
                    ),
            if (_kind == MaterialKind.lien) AppTextField(label: 'Adresse', controller: _url, keyboardType: TextInputType.url, hint: 'https://…', onChanged: (_) => setState(() {})),
            const SizedBox(height: Space.s3),
            TextField(
              controller: _body,
              minLines: _kind == MaterialKind.texte ? 4 : 2,
              maxLines: 8,
              maxLength: _kind == MaterialKind.texte ? 4000 : 500,
              onChanged: (_) => setState(() {}),
              decoration: InputDecoration(labelText: _kind == MaterialKind.texte ? 'Texte' : 'Note (facultatif)'),
            ),
            FilledButton(onPressed: _busy || !_ready ? null : _save, child: const Text('Ajouter')),
          ]),
        ),
      );
}

class _Assignments extends ConsumerWidget {
  const _Assignments({required this.c});
  final CourseDetail c;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final id = c.summary.id;
    final list = ref.watch(courseAssignmentsProvider(id));
    return RefreshIndicator(
      onRefresh: () => ref.refresh(courseAssignmentsProvider(id).future),
      child: AsyncView(
        value: list,
        onRetry: () => ref.invalidate(courseAssignmentsProvider(id)),
        builder: (items) => ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
          if (c.canEdit)
            Padding(
              padding: const EdgeInsets.all(Space.s4),
              child: FilledButton.icon(
                onPressed: () => context.push('/cours/$id/devoirs/nouveau').then((_) => ref.invalidate(courseAssignmentsProvider(id))),
                icon: const Icon(Icons.add),
                label: const Text('Nouveau devoir'),
              ),
            ),
          if (items.isEmpty)
            EmptyState(
              icon: Icons.assignment_outlined,
              title: 'Aucun devoir',
              text: c.isTeacher ? 'Créez un devoir : les étudiants sont prévenus et le rappel part 24 h avant la date limite.' : 'Les devoirs du cours apparaîtront ici.',
            ),
          for (final a in items) AssignmentRow(a),
        ]),
      ),
    );
  }
}

class _People extends ConsumerStatefulWidget {
  const _People({required this.c});
  final CourseDetail c;

  @override
  ConsumerState<_People> createState() => _PeopleState();
}

class _PeopleState extends ConsumerState<_People> {
  final _q = TextEditingController();
  List<TeacherOption> _options = const [];

  String get _id => widget.c.summary.id;

  @override
  void dispose() {
    _q.dispose();
    super.dispose();
  }

  Future<void> _act(Future<Object?> Function(ClassroomClient api) call, [String? done]) async {
    try {
      await guard(call(ref.read(apiProvider).classroom));
      ref.invalidate(_peopleProvider(_id));
      ref.invalidate(courseProvider(_id));
      if (mounted && done != null) showToast(context, done);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  Future<void> _search(String q) async {
    if (q.trim().length < 2) return setState(() => _options = const []);
    try {
      final r = await guard(ref.read(apiProvider).classroom.searchCourseTeachers(q: q.trim()));
      if (mounted) setState(() => _options = r);
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    final c = widget.c;
    final people = ref.watch(_peopleProvider(_id));
    final text = Theme.of(context).textTheme;
    Widget title(String s) => Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s1), child: Text(s, style: text.titleMedium));
    return RefreshIndicator(
      onRefresh: () => ref.refresh(_peopleProvider(_id).future),
      child: AsyncView(
        value: people,
        onRetry: () => ref.invalidate(_peopleProvider(_id)),
        builder: (d) {
          final byClass = <String, List<CourseStudentDto>>{};
          for (final s in d.students) {
            byClass.putIfAbsent(s.className ?? 'Autre', () => []).add(s);
          }
          return ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
            title('Enseignants'),
            for (final x in d.teachers)
              ListTile(
                title: Text(x.name),
                subtitle: Text(x.role == TeacherRole.proprietaire ? 'propriétaire' : 'co-enseignant'),
                trailing: c.isOwner && c.canEdit && x.role != TeacherRole.proprietaire
                    ? TextButton(
                        onPressed: () async {
                          if (!await confirmAction(context, 'Retirer ${x.name} du cours ?', action: 'Retirer', danger: true)) return;
                          await _act((api) => api.removeCourseTeacher(id: _id, userId: x.userId).then((_) => null), 'Co-enseignant retiré : il n\'a plus accès au cours.');
                        },
                        child: const Text('Retirer'),
                      )
                    : null,
              ),
            if (c.isOwner && c.canEdit) ...[
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: Space.s4),
                child: TextField(
                  controller: _q,
                  onChanged: _search,
                  decoration: const InputDecoration(labelText: 'Ajouter un co-enseignant', hintText: 'Nom de l\'enseignant', prefixIcon: Icon(Icons.search)),
                ),
              ),
              for (final o in _options.where((o) => !d.teachers.any((x) => x.userId == o.userId)))
                ListTile(
                  leading: const Icon(Icons.person_add_alt),
                  title: Text(o.name),
                  onTap: () {
                    _q.clear();
                    setState(() => _options = const []);
                    _act((api) => api.addCourseTeacher(id: _id, body: UserIdRequest(userId: o.userId)), 'Co-enseignant ajouté.');
                  },
                ),
            ],
            if (d.requests.isNotEmpty) ...[
              title('Demandes avec le code d\'accès · ${d.requests.length}'),
              for (final s in d.requests)
                ListTile(
                  title: Text(s.name),
                  subtitle: Text(s.className ?? 'sans classe'),
                  trailing: Row(mainAxisSize: MainAxisSize.min, children: [
                    IconButton(tooltip: 'Accepter', icon: Icon(Icons.check_circle_outline, color: context.tokens.mintInk), onPressed: () => _act((api) => api.acceptCourseRequest(id: _id, userId: s.userId))),
                    IconButton(tooltip: 'Refuser', icon: const Icon(Icons.close), onPressed: () => _act((api) => api.refuseCourseRequest(id: _id, userId: s.userId))),
                  ]),
                ),
            ],
            title('Étudiants · ${d.students.length}'),
            if (d.students.isEmpty)
              Padding(padding: const EdgeInsets.symmetric(horizontal: Space.s4), child: Text('Aucun étudiant vérifié dans les classes du cours pour le moment.', style: text.bodySmall)),
            for (final e in byClass.entries) ...[
              Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, 0), child: Text('${e.key} · ${e.value.length}', style: text.labelLarge)),
              for (final s in e.value)
                ListTile(
                  dense: true,
                  title: Text(s.name),
                  subtitle: s.origin == MemberSource.code ? const Text('code d\'accès') : null,
                  trailing: c.canEdit
                      ? TextButton(
                          onPressed: () async {
                            if (!await confirmAction(context, 'Retirer ${s.name} du cours ?', text: 'Ses rendus et ses notes restent visibles par les enseignants.', action: 'Retirer', danger: true)) {
                              return;
                            }
                            await _act((api) => api.removeCourseStudent(id: _id, userId: s.userId));
                          },
                          child: const Text('Retirer'),
                        )
                      : null,
                ),
            ],
            if (d.removed.isNotEmpty) ...[
              title('Étudiants retirés'),
              for (final s in d.removed)
                ListTile(
                  dense: true,
                  title: Text(s.name),
                  subtitle: s.className != null ? Text(s.className!) : null,
                  trailing: c.canEdit ? TextButton(onPressed: () => _act((api) => api.restoreCourseStudent(id: _id, userId: s.userId)), child: const Text('Réintégrer')) : null,
                ),
            ],
          ]);
        },
      ),
    );
  }
}

class _Settings extends ConsumerWidget {
  const _Settings({required this.c});
  final CourseDetail c;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final id = c.summary.id;
    final text = Theme.of(context).textTheme;
    final used = c.storageBytes ?? 0;
    final ratio = used / c.storageQuotaBytes;
    Future<void> run(Future<CourseDetail> Function(ClassroomClient api) call, String done) async {
      try {
        await guard(call(ref.read(apiProvider).classroom));
        ref.invalidate(courseProvider(id));
        ref.invalidate(coursesProvider);
        if (context.mounted) showToast(context, done);
      } catch (e) {
        if (context.mounted) showToast(context, e.toString());
      }
    }

    return ListView(padding: const EdgeInsets.all(Space.s4), children: [
      Text('Code d\'accès', style: text.titleMedium),
      Text('Pour un étudiant d\'une autre classe (redoublant, cours commun). Chaque demande est validée par un enseignant.', style: text.bodySmall),
      const SizedBox(height: Space.s2),
      Row(children: [
        SelectableText(c.accessCode ?? '—', style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w700, letterSpacing: 2)),
        const Spacer(),
        IconButton(
          tooltip: 'Copier',
          icon: const Icon(Icons.copy),
          onPressed: () {
            Clipboard.setData(ClipboardData(text: c.accessCode ?? ''));
            showToast(context, 'Code copié.');
          },
        ),
        if (c.canEdit) TextButton(onPressed: () => run((api) => api.regenerateCourseCode(id: id), 'Nouveau code : l\'ancien ne fonctionne plus.'), child: const Text('Nouveau code')),
      ]),
      const Divider(height: Space.s6),
      if (c.canEdit)
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.edit_outlined),
          title: const Text('Modifier le titre, la matière, les classes'),
          trailing: const Icon(Icons.chevron_right),
          onTap: () => context.push('/cours/$id/modifier').then((_) => ref.invalidate(courseProvider(id))),
        ),
      ListTile(
        contentPadding: EdgeInsets.zero,
        leading: const Icon(Icons.table_chart_outlined),
        title: const Text('Exporter les notes (CSV, Excel)'),
        subtitle: const Text('Ouvre le fichier sur le site'),
        trailing: const Icon(Icons.open_in_new, size: 18),
        onTap: () => openExternal(context, webUrl('/cours/$id?onglet=parametres').toString()),
      ),
      ListTile(contentPadding: EdgeInsets.zero, leading: const Icon(Icons.storage_outlined), title: const Text('Espace utilisé'), subtitle: Text('${formatBytes(used)} sur 2 Go${ratio >= .8 ? ' · ${(ratio * 100).round()} %' : ''}')),
      if (c.isOwner) ...[
        const SizedBox(height: Space.s3),
        c.summary.status == CourseStatus.actif
            ? OutlinedButton(
                onPressed: () async {
                  if (!await confirmAction(context, 'Archiver ce cours ?', text: 'Fin du semestre : le cours passe en lecture seule (toujours consultable), plus aucun rendu possible.', action: 'Archiver')) {
                    return;
                  }
                  await run((api) => api.archiveCourse(id: id), 'Cours archivé.');
                },
                child: const Text('Archiver le cours'),
              )
            : FilledButton(onPressed: () => run((api) => api.unarchiveCourse(id: id), 'Cours de nouveau actif.'), child: const Text('Désarchiver')),
      ],
    ]);
  }
}

// ---------------------------------------------------------------- Nouveau cours / modifier

final _subjectsProvider = FutureProvider.autoDispose.family<List<SubjectOption>, ({String program, int level})>(
    (ref, k) => guard(ref.read(apiProvider).classroom.getCourseSubjects(program: k.program, level: k.level)));

/// Nouveau cours (enseignant pilote) ou modifier : filière, niveau, matière de l'emploi du temps, titre,
/// semestre, classes inscrites automatiquement, description.
class CourseFormPage extends ConsumerStatefulWidget {
  const CourseFormPage({super.key, this.editId});
  final String? editId;

  @override
  ConsumerState<CourseFormPage> createState() => _CourseFormPageState();
}

class _CourseFormPageState extends ConsumerState<CourseFormPage> {
  final _title = TextEditingController(), _description = TextEditingController();
  String? _program, _subject;
  int? _level;
  Semester _semester = Semester.s1;
  final _classes = <String>{};
  bool _busy = false, _prefilled = false;
  Object? _error;

  @override
  void dispose() {
    _title.dispose();
    _description.dispose();
    super.dispose();
  }

  void _prefill(CourseDetail c) {
    if (_prefilled) return;
    _prefilled = true;
    _program = c.summary.program;
    _level = c.summary.level;
    _subject = c.subjectKey;
    _title.text = c.summary.title;
    _description.text = c.description ?? '';
    _semester = c.summary.semester;
    _classes.addAll(c.classList.map((x) => x.id));
  }

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    final body = CourseRequest(
      title: _title.text.trim(),
      description: _description.text.trim().isEmpty ? null : _description.text.trim(),
      subjectKey: _subject!,
      program: _program!,
      level: _level!,
      semester: _semester,
      classIds: _classes.toList(),
    );
    try {
      final api = ref.read(apiProvider).classroom;
      final c = await guard(widget.editId == null ? api.createCourse(body: body) : api.updateCourse(id: widget.editId!, body: body));
      ref.invalidate(coursesProvider);
      if (!mounted) return;
      showToast(context, widget.editId == null ? 'Cours créé : les étudiants des classes choisies y sont inscrits.' : 'Cours enregistré.');
      context.pushReplacement('/cours/${c.summary.id}');
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (widget.editId case final id?) {
      final existing = ref.watch(courseProvider(id));
      if (existing.value case final c?) {
        _prefill(c);
      } else {
        return Scaffold(appBar: AppBar(title: const Text('Modifier le cours')), body: AsyncView(value: existing, onRetry: () => ref.invalidate(courseProvider(id)), builder: (_) => const SizedBox.shrink()));
      }
    }
    final tree = ref.watch(groupTreeProvider);
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(title: Text(widget.editId == null ? 'Nouveau cours' : 'Modifier le cours')),
      body: AsyncView(
        value: tree,
        onRetry: () => ref.invalidate(groupTreeProvider),
        builder: (data) {
          final programs = data.programs;
          final levels = programs.where((p) => p.program == _program).firstOrNull?.levels ?? const <GroupTreeLevel>[];
          final classes = [
            for (final td in levels.where((l) => l.level == _level).firstOrNull?.tds ?? const <GroupTreeTd>[]) ...td.tps,
          ];
          final subjects = _program != null && _level != null ? ref.watch(_subjectsProvider((program: _program!, level: _level!))) : null;
          final subjectList = subjects?.value ?? const <SubjectOption>[];
          final ready = _subject != null && subjectList.any((s) => s.key == _subject) && _title.text.trim().isNotEmpty && _classes.isNotEmpty;
          return ListView(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7), children: [
            AppSelect<String>(
              label: 'Filière',
              value: _program,
              items: [for (final p in programs) (p.program, '${p.program} — ${p.name}')],
              onChanged: (v) => setState(() {
                _program = v;
                _level = null;
                _subject = null;
                _classes.clear();
              }),
            ),
            const SizedBox(height: Space.s3),
            AppSelect<int>(
              label: 'Niveau',
              value: _level,
              items: [for (final l in levels) (l.level, '${l.level}${l.level == 1 ? 're' : 'e'} année')],
              onChanged: (v) => setState(() {
                _level = v;
                _subject = null;
                _classes.clear();
              }),
            ),
            const SizedBox(height: Space.s3),
            if (subjects?.isLoading ?? false) const LinearProgressIndicator(),
            AppSelect<String>(
              label: 'Matière (emploi du temps)',
              value: subjectList.any((s) => s.key == _subject) ? _subject : null,
              items: [for (final s in subjectList) (s.key, s.name)],
              onChanged: (v) => setState(() {
                _subject = v;
                if (_title.text.isEmpty) _title.text = subjectList.firstWhere((s) => s.key == v, orElse: () => const SubjectOption(key: '', name: '')).name;
              }),
            ),
            if (subjects?.value?.isEmpty ?? false) Text('Aucune matière dans l\'emploi du temps.', style: text.bodySmall),
            const SizedBox(height: Space.s3),
            AppTextField(label: 'Titre du cours', controller: _title, hint: 'Électronique analogique', onChanged: (_) => setState(() {})),
            const SizedBox(height: Space.s3),
            SegmentedButton<Semester>(
              segments: const [ButtonSegment(value: Semester.s1, label: Text('Semestre 1')), ButtonSegment(value: Semester.s2, label: Text('Semestre 2'))],
              selected: {_semester},
              showSelectedIcon: false,
              onSelectionChanged: (s) => setState(() => _semester = s.first),
            ),
            const SizedBox(height: Space.s4),
            Text('Classes', style: text.titleMedium),
            if (classes.isEmpty) Text('Choisissez la filière et le niveau.', style: text.bodySmall),
            for (final g in classes)
              CheckboxListTile(
                contentPadding: EdgeInsets.zero,
                controlAffinity: ListTileControlAffinity.leading,
                dense: true,
                title: Text(g.displayName ?? g.fullName),
                value: _classes.contains(g.groupId),
                onChanged: (on) => setState(() => on == true ? _classes.add(g.groupId) : _classes.remove(g.groupId)),
              ),
            const SizedBox(height: Space.s3),
            TextField(
              controller: _description,
              minLines: 3,
              maxLines: 8,
              maxLength: 4000,
              decoration: const InputDecoration(labelText: 'Description (facultatif)', hintText: 'Objectifs, organisation, modalités d\'évaluation…'),
            ),
            Text('Les étudiants vérifiés des classes choisies sont inscrits automatiquement (et suivent un changement de classe). Les autres rejoignent avec le code d\'accès.',
                style: text.bodySmall),
            const SizedBox(height: Space.s4),
            if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
            FilledButton(onPressed: _busy || !ready ? null : _save, child: Text(widget.editId == null ? 'Créer le cours' : 'Enregistrer')),
          ]);
        },
      ),
    );
  }
}
