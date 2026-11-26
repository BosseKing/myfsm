import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../../core/widgets/markdown_view.dart';
import '../../core/widgets/report_sheet.dart' show confirmAction;
import 'classroom_pages.dart';

final assignmentProvider = FutureProvider.autoDispose.family<AssignmentDetail, String>((ref, id) => guard(ref.read(apiProvider).classroom.getAssignment(id: id)));
final _mineProvider = FutureProvider.autoDispose.family<MySubmission, String>((ref, id) => guard(ref.read(apiProvider).classroom.getMySubmission(id: id)));
final _tableProvider = FutureProvider.autoDispose.family<SubmissionTable, String>((ref, id) => guard(ref.read(apiProvider).classroom.getSubmissionTable(id: id)));
final _groupsProvider = FutureProvider.autoDispose.family<GroupsView, String>((ref, id) => guard(ref.read(apiProvider).classroom.getAssignmentGroups(id: id)));
final _submissionProvider = FutureProvider.autoDispose.family<SubmissionView, String>((ref, id) => guard(ref.read(apiProvider).classroom.getSubmission(id: id)));

const _lateText = {LatePolicy.acceptesEnRetard: 'retards acceptés (marqués)', LatePolicy.refuses: 'retards refusés'};

/// Date et heure « de Tunis » saisies → texte attendu par le serveur (« 2026-12-01T23:59:59 »).
String _tunisInput(DateTime d) => DateFormat("yyyy-MM-dd'T'HH:mm").format(d) + (d.hour == 23 && d.minute == 59 ? ':59' : '');

Future<DateTime?> _pickDateTime(BuildContext context, DateTime initial) async {
  final now = DateTime.now();
  final day = await showDatePicker(context: context, initialDate: initial, firstDate: DateTime(now.year - 1), lastDate: DateTime(now.year + 2));
  if (day == null || !context.mounted) return null;
  final time = await showTimePicker(context: context, initialTime: TimeOfDay.fromDateTime(initial));
  if (time == null) return null;
  return DateTime(day.year, day.month, day.day, time.hour, time.minute);
}

/// Un devoir : vue étudiant (énoncé, rendu, groupe, note, accusé de réception) ou enseignant
/// (rendus et notes, groupes, prolongations, énoncé), comme le site.
class AssignmentPage extends ConsumerWidget {
  const AssignmentPage({super.key, required this.courseId, required this.id});
  final String courseId, id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final a = ref.watch(assignmentProvider(id));
    return Scaffold(
      appBar: AppBar(
        title: Text(a.value?.summary.title ?? 'Devoir'),
        actions: [
          if (a.value?.canEdit == true)
            IconButton(
              tooltip: 'Modifier',
              icon: const Icon(Icons.edit_outlined),
              onPressed: () => context.push('/cours/$courseId/devoirs/$id/modifier').then((_) => ref.invalidate(assignmentProvider(id))),
            ),
        ],
      ),
      body: AsyncView(
        value: a,
        onRetry: () => ref.invalidate(assignmentProvider(id)),
        builder: (a) => a.isTeacher ? _TeacherView(a: a) : _StudentView(a: a),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.a});
  final AssignmentDetail a;

  @override
  Widget build(BuildContext context) {
    final s = a.summary;
    final text = Theme.of(context).textTheme;
    final t = context.tokens;
    return Container(
      width: double.infinity,
      color: t.surface,
      padding: const EdgeInsets.all(Space.s4),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(s.courseTitle.toUpperCase(), style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, letterSpacing: .5, color: t.accent)),
        Text(s.title, style: text.titleLarge),
        const SizedBox(height: Space.s1),
        Wrap(crossAxisAlignment: WrapCrossAlignment.center, spacing: Space.s2, children: [
          const Icon(Icons.schedule, size: 18),
          Text('À rendre le ${formatDue(s.myDueAt)} (heure de Tunis)${s.myDueAt != s.dueAt ? ' · prolongation' : ''}'),
          StatusBadge(s.myStatus),
        ]),
        Text('Sur ${points(s.maxPoints)} points · ${s.mode == SubmissionMode.groupe ? 'en groupe de ${a.groupMin} à ${a.groupMax}' : 'individuel'} · ${_lateText[s.latePolicy]}',
            style: text.bodySmall),
      ]),
    );
  }
}

class _Statement extends StatelessWidget {
  const _Statement({required this.a});
  final AssignmentDetail a;

  @override
  Widget build(BuildContext context) {
    if (a.statement.isEmpty && a.attachments.isEmpty) return const SizedBox.shrink();
    return _Card(title: 'Énoncé', children: [
      if (a.statement.isNotEmpty) MarkdownView(a.statement),
      for (final f in a.attachments) FileRow(f),
    ]);
  }
}

class _Card extends StatelessWidget {
  const _Card({required this.title, required this.children, this.trailing});
  final String title;
  final List<Widget> children;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Card(
        margin: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, 0),
        child: Padding(
          padding: const EdgeInsets.all(Space.s4),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(children: [Expanded(child: Text(title, style: Theme.of(context).textTheme.titleMedium)), ?trailing]),
            const SizedBox(height: Space.s2),
            ...children,
          ]),
        ),
      );
}

// ---------------------------------------------------------------- Étudiant

class _StudentView extends ConsumerWidget {
  const _StudentView({required this.a});
  final AssignmentDetail a;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final id = a.summary.id;
    final mine = ref.watch(_mineProvider(id));
    return RefreshIndicator(
      onRefresh: () => ref.refresh(_mineProvider(id).future),
      child: ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
        _Header(a: a),
        _Statement(a: a),
        ...mine.when(
          loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 120))],
          error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
          data: (m) => [
            if (m.grade case final g?)
              _Card(title: 'Ma note', children: [
                Text.rich(TextSpan(children: [
                  TextSpan(text: points(g.points), style: const TextStyle(fontSize: 28, fontWeight: FontWeight.w700)),
                  TextSpan(text: ' / ${points(g.maxPoints)}'),
                ])),
                if (g.comment != null) Padding(padding: const EdgeInsets.only(top: Space.s2), child: Text('« ${g.comment} »', style: const TextStyle(fontStyle: FontStyle.italic))),
                if (g.average != null) Text('Moyenne des notes publiées : ${points(g.average)} / ${points(g.maxPoints)}', style: Theme.of(context).textTheme.bodySmall),
                Text('Seul vous voyez votre note.', style: Theme.of(context).textTheme.bodySmall),
              ]),
            if (a.summary.mode == SubmissionMode.groupe && !m.readOnly) _StudentGroups(a: a, onChanged: () => ref.invalidate(_mineProvider(id))),
            _SubmitCard(a: a, m: m, onDone: () {
              ref.invalidate(_mineProvider(id));
              ref.invalidate(todoProvider);
            }),
            if (m.versions.isNotEmpty)
              _Card(title: 'Accusé de réception', children: [
                Text('Date et heure enregistrées par le serveur (heure de Tunis). L\'empreinte SHA-256 identifie exactement chaque fichier reçu.',
                    style: Theme.of(context).textTheme.bodySmall),
                for (final v in m.versions) ...[
                  const Divider(),
                  Wrap(spacing: Space.s2, children: [
                    Text('Version ${v.number}', style: const TextStyle(fontWeight: FontWeight.w700)),
                    if (v.current) Text('version actuelle', style: TextStyle(color: context.tokens.mintInk, fontWeight: FontWeight.w600)),
                    if (v.lateValue) Text('en retard', style: TextStyle(color: context.tokens.sunInk, fontWeight: FontWeight.w600)),
                  ]),
                  Text('Reçue le ${formatExact(v.submittedAt)} · déposée par ${v.submittedBy.name}', style: Theme.of(context).textTheme.bodySmall),
                  for (final f in v.files) FileRow(f, showHash: true),
                ],
              ]),
          ],
        ),
      ]),
    );
  }
}

/// Dépôt : fichiers de la version actuelle repris, ajout ou retrait, puis « Rendre » (nouvelle version horodatée).
class _SubmitCard extends ConsumerStatefulWidget {
  const _SubmitCard({required this.a, required this.m, required this.onDone});
  final AssignmentDetail a;
  final MySubmission m;
  final VoidCallback onDone;

  @override
  ConsumerState<_SubmitCard> createState() => _SubmitCardState();
}

class _SubmitCardState extends ConsumerState<_SubmitCard> {
  late List<CourseFileDto> _files = _current();
  String? _versionId;
  bool _busy = false;

  List<CourseFileDto> _current() {
    final current = widget.m.versions.where((v) => v.current).firstOrNull;
    _versionId = current?.id;
    return [...?current?.files.where((f) => f.kept)];
  }

  @override
  void didUpdateWidget(covariant _SubmitCard old) {
    super.didUpdateWidget(old);
    if (widget.m.versions.where((v) => v.current).firstOrNull?.id != _versionId) _files = _current();
  }

  Future<void> _submit() async {
    final late = widget.m.effectiveDue.isBefore(DateTime.now());
    if (late && !await confirmAction(context, 'Rendre en retard ?', text: 'La date limite est passée : ce rendu sera marqué en retard.', action: 'Rendre')) return;
    setState(() => _busy = true);
    try {
      final d = await guard(ref.read(apiProvider).classroom.submit(id: widget.a.summary.id, body: SubmitRequest(fileIds: [for (final f in _files) f.id])));
      widget.onDone();
      if (mounted) showToast(context, 'Rendu enregistré le ${formatExact(d.versions.first.submittedAt)} : l\'accusé de réception est ci-dessous.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final m = widget.m;
    final late = m.effectiveDue.isBefore(DateTime.now());
    final current = m.versions.where((v) => v.current).firstOrNull;
    final changed = _files.map((f) => f.id).join(',') != (current?.files.map((f) => f.id).join(',') ?? '');
    final total = _files.fold<int>(0, (s, f) => s + f.sizeBytes);
    final text = Theme.of(context).textTheme;
    return _Card(title: 'Mon rendu', trailing: StatusBadge(m.status), children: [
      if (!m.canSubmit)
        Text(m.cannotSubmitReason ?? 'Rendu impossible.')
      else ...[
        Text(late ? 'La date limite est passée : votre rendu sera marqué en retard.' : 'Modifiable jusqu\'à la date limite (${dueIn(m.effectiveDue)}). Chaque dépôt crée une nouvelle version.',
            style: text.bodySmall),
        for (final f in _files) FileRow(f, onRemove: () => setState(() => _files.remove(f))),
        const SizedBox(height: Space.s2),
        FileUploader(
          courseId: widget.a.summary.courseId,
          purpose: FilePurpose.rendu,
          disabled: _files.length >= 10,
          onUploaded: (f) => setState(() => _files.add(f)),
        ),
        const SizedBox(height: Space.s2),
        Text('${_files.length}/10 fichiers · ${(total / 1024 / 1024).toStringAsFixed(1)} Mo / 50 Mo. PDF, photos, DOCX, PPTX ou ZIP, 25 Mo par fichier ; plusieurs photos deviennent un seul PDF.',
            style: text.bodySmall),
        const SizedBox(height: Space.s3),
        FilledButton(
          onPressed: _busy || _files.isEmpty || !changed ? null : _submit,
          child: _busy ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2)) : Text(m.versions.isEmpty ? 'Rendre' : 'Rendre une nouvelle version'),
        ),
      ],
    ]);
  }
}

class _StudentGroups extends ConsumerStatefulWidget {
  const _StudentGroups({required this.a, required this.onChanged});
  final AssignmentDetail a;
  final VoidCallback onChanged;

  @override
  ConsumerState<_StudentGroups> createState() => _StudentGroupsState();
}

class _StudentGroupsState extends ConsumerState<_StudentGroups> {
  final _name = TextEditingController();
  String? _invite;

  String get _id => widget.a.summary.id;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _act(Future<GroupsView> Function(ClassroomClient api) call, [String? done]) async {
    try {
      await guard(call(ref.read(apiProvider).classroom));
      ref.invalidate(_groupsProvider(_id));
      widget.onChanged();
      if (mounted && done != null) showToast(context, done);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final a = widget.a;
    final view = ref.watch(_groupsProvider(_id));
    final text = Theme.of(context).textTheme;
    return view.when(
      loading: () => const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 80)),
      error: (e, _) => Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e)),
      data: (v) {
        final mine = v.groups.where((g) => g.mine).firstOrNull;
        return _Card(title: 'Mon groupe', children: [
          if (a.formation == GroupFormation.etudiants && a.groupsLockAt != null)
            Text(v.locked ? 'Groupes verrouillés : seul l\'enseignant peut encore les modifier.' : 'Groupes à former avant le ${formatDue(a.groupsLockAt!)}.', style: text.bodySmall),
          if (a.formation == GroupFormation.enseignant) Text('L\'enseignant compose les groupes.', style: text.bodySmall),
          if (mine != null) ...[
            Text('${mine.name} : ${mine.members.map((p) => p.name).join(', ')}', style: const TextStyle(fontWeight: FontWeight.w600)),
            if (mine.invited.isNotEmpty) Text('Invités : ${mine.invited.map((p) => p.name).join(', ')}', style: text.bodySmall),
            if (v.studentsCanEdit && !mine.full)
              Row(children: [
                Expanded(
                  child: AppSelect<String>(
                    label: 'Inviter un camarade sans groupe',
                    value: _invite,
                    items: [for (final p in v.withoutGroup) (p.userId, p.name)],
                    onChanged: (x) => setState(() => _invite = x),
                  ),
                ),
                const SizedBox(width: Space.s2),
                FilledButton(
                  onPressed: _invite == null
                      ? null
                      : () {
                          final user = _invite!;
                          setState(() => _invite = null);
                          _act((api) => api.inviteToAssignmentGroup(id: _id, groupId: mine.id, body: GroupMembersRequest(userIds: [user])), 'Invitation envoyée.');
                        },
                  child: const Text('Inviter'),
                ),
              ]),
            if (v.studentsCanEdit)
              Align(
                alignment: Alignment.centerLeft,
                child: TextButton(
                  onPressed: () async {
                    if (!await confirmAction(context, 'Quitter ce groupe ?', action: 'Quitter', danger: true)) return;
                    await _act((api) => api.leaveAssignmentGroup(id: _id, groupId: mine.id));
                  },
                  child: Text('Quitter le groupe', style: TextStyle(color: context.tokens.danger)),
                ),
              ),
          ] else ...[
            for (final g in v.myInvitations)
              ListTile(
                contentPadding: EdgeInsets.zero,
                title: Text('${g.name} vous invite'),
                subtitle: Text(g.members.map((p) => p.name).join(', ')),
                trailing: Row(mainAxisSize: MainAxisSize.min, children: [
                  IconButton(tooltip: 'Accepter', icon: Icon(Icons.check_circle_outline, color: context.tokens.mintInk), onPressed: () => _act((api) => api.acceptAssignmentGroupInvitation(id: _id, groupId: g.id))),
                  IconButton(tooltip: 'Refuser', icon: const Icon(Icons.close), onPressed: () => _act((api) => api.declineAssignmentGroupInvitation(id: _id, groupId: g.id))),
                ]),
              ),
            if (v.studentsCanEdit)
              Row(children: [
                Expanded(child: TextField(controller: _name, maxLength: 60, decoration: const InputDecoration(hintText: 'Nom du groupe (facultatif)', counterText: ''))),
                const SizedBox(width: Space.s2),
                FilledButton(
                  onPressed: () => _act((api) => api.createAssignmentGroup(id: _id, body: CreateGroupRequest(name: _name.text.trim().isEmpty ? null : _name.text.trim(), memberIds: null))),
                  child: const Text('Créer mon groupe'),
                ),
              ])
            else
              Text('Vous n\'avez pas de groupe${v.locked || a.formation == GroupFormation.enseignant ? ' : vous pouvez rendre seul, ou demander à l\'enseignant de vous placer.' : '.'}',
                  style: text.bodySmall),
          ],
        ]);
      },
    );
  }
}

// ---------------------------------------------------------------- Enseignant

class _TeacherView extends ConsumerStatefulWidget {
  const _TeacherView({required this.a});
  final AssignmentDetail a;

  @override
  ConsumerState<_TeacherView> createState() => _TeacherViewState();
}

class _TeacherViewState extends ConsumerState<_TeacherView> {
  String _tab = 'rendus';

  @override
  Widget build(BuildContext context) {
    final a = widget.a;
    final id = a.summary.id;
    final table = ref.watch(_tableProvider(id));
    final tabs = {'rendus': 'Rendus', if (a.summary.mode == SubmissionMode.groupe) 'groupes': 'Groupes', 'prolongations': 'Prolongations', 'enonce': 'Énoncé'};
    return RefreshIndicator(
      onRefresh: () async {
        ref.invalidate(_tableProvider(id));
        ref.invalidate(_groupsProvider(id));
      },
      child: ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
        _Header(a: a),
        SizedBox(
          height: 52,
          child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2), children: [
            for (final e in tabs.entries) ...[
              ChoiceChip(label: Text(e.value), selected: _tab == e.key, onSelected: (_) => setState(() => _tab = e.key)),
              const SizedBox(width: Space.s2),
            ],
          ]),
        ),
        ...table.when(
          loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 120))],
          error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
          data: (t) => switch (_tab) {
            'groupes' => [_TeacherGroups(a: a)],
            'prolongations' => [_Extensions(t: t)],
            'enonce' => [_Statement(a: a)],
            _ => [_Submissions(t: t)],
          },
        ),
      ]),
    );
  }
}

class _Submissions extends ConsumerStatefulWidget {
  const _Submissions({required this.t});
  final SubmissionTable t;

  @override
  ConsumerState<_Submissions> createState() => _SubmissionsState();
}

class _SubmissionsState extends ConsumerState<_Submissions> {
  ExportDto? _export;
  bool _busy = false;

  Future<void> _publish() async {
    final t = widget.t;
    if (!await confirmAction(context, 'Publier ${t.drafts} note${t.drafts > 1 ? 's' : ''} ?', text: 'Chaque étudiant voit seulement sa propre note.', action: 'Publier')) return;
    try {
      final r = await guard(ref.read(apiProvider).classroom.publishGrades(id: t.assignment.summary.id, body: const PublishGradesRequest(userIds: null)));
      ref.invalidate(_tableProvider(t.assignment.summary.id));
      if (mounted) showToast(context, '${r.published} note${r.published > 1 ? 's' : ''} publiée${r.published > 1 ? 's' : ''} : chaque étudiant est prévenu.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  /// Archive ZIP de tous les rendus : préparée par le serveur, on vérifie jusqu'à ce qu'elle soit prête.
  Future<void> _zip() async {
    setState(() => _busy = true);
    final api = ref.read(apiProvider).classroom;
    try {
      var e = await guard(api.exportSubmissions(id: widget.t.assignment.summary.id));
      for (var i = 0; i < 40 && e.status != ExportStatus.pret && e.status != ExportStatus.echec; i++) {
        await Future<void>.delayed(const Duration(milliseconds: 1500));
        if (!mounted) return;
        e = await guard(api.getSubmissionsExport(id: e.id));
      }
      if (!mounted) return;
      setState(() => _export = e);
      if (e.status == ExportStatus.echec) showToast(context, e.error ?? 'Échec de l\'archive.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = widget.t;
    final a = t.assignment;
    final submitted = t.rows.where((r) => r.lastSubmittedAt != null).length;
    final text = Theme.of(context).textTheme;
    final tokens = context.tokens;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Padding(
        padding: const EdgeInsets.symmetric(horizontal: Space.s4),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('$submitted rendu${submitted > 1 ? 's' : ''} sur ${t.rows.where((r) => !r.leftCourse).length}', style: text.titleMedium),
          Text('${t.published} publiée${t.published > 1 ? 's' : ''} · ${t.drafts} en brouillon${t.average != null ? ' · moyenne ${points(t.average)}' : ''}', style: text.bodySmall),
          Wrap(spacing: Space.s2, children: [
            FilledButton(onPressed: t.drafts == 0 || !a.canEdit ? null : _publish, child: const Text('Publier les notes')),
            if (_export?.status == ExportStatus.pret && _export?.url != null)
              OutlinedButton.icon(onPressed: () => openExternal(context, _export!.url!), icon: const Icon(Icons.download, size: 18), label: Text('Archive prête (${_export!.fileCount} fichiers)'))
            else
              OutlinedButton(onPressed: submitted == 0 || _busy ? null : _zip, child: _busy ? const SizedBox.square(dimension: 16, child: CircularProgressIndicator(strokeWidth: 2)) : const Text('Tous les rendus (ZIP)')),
          ]),
        ]),
      ),
      if (t.rows.isEmpty) const EmptyState(icon: Icons.group_outlined, title: 'Aucun étudiant inscrit'),
      for (final r in t.rows)
        Material(
          color: tokens.surface,
          child: ListTile(
            shape: Border(bottom: BorderSide(color: tokens.border)),
            title: Text(r.name, style: TextStyle(fontWeight: FontWeight.w600, color: r.leftCourse ? tokens.textSecondary : null)),
            subtitle: Text([
              if (r.groupId != null) r.grades.map((g) => g.name).join(', ') else ?r.className,
              if (r.leftCourse) 'a quitté le cours',
              r.lastSubmittedAt != null ? 'rendu ${formatDue(r.lastSubmittedAt!)}${r.versionCount > 1 ? ' · v${r.versionCount}' : ''}' : 'aucun rendu',
              if (r.effectiveDue != a.summary.dueAt) 'prolongé',
            ].join(' · ')),
            trailing: Column(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.end, children: [
              StatusBadge(r.status),
              Text(r.grades.map((g) => '${points(g.points)}${g.status == GradeStatus.brouillon ? ' (brouillon)' : ''}').join(' · '), style: text.bodySmall),
            ]),
            onTap: () => showModalBottomSheet<void>(
              context: context,
              isScrollControlled: true,
              showDragHandle: true,
              builder: (_) => _GradeSheet(a: a, row: r, onDone: () => ref.invalidate(_tableProvider(a.summary.id))),
            ),
          ),
        ),
    ]);
  }
}

/// Correction : versions et fichiers, note et commentaire, en brouillon puis publiés ; rouvrir un rendu noté.
class _GradeSheet extends ConsumerStatefulWidget {
  const _GradeSheet({required this.a, required this.row, required this.onDone});
  final AssignmentDetail a;
  final SubmissionRow row;
  final VoidCallback onDone;

  @override
  ConsumerState<_GradeSheet> createState() => _GradeSheetState();
}

class _GradeSheetState extends ConsumerState<_GradeSheet> {
  late final Map<String, (TextEditingController, TextEditingController)> _values = {
    for (final g in widget.row.grades)
      g.userId: (
        TextEditingController(text: g.points == null ? '' : points(g.points).replaceAll(' ', '').replaceAll(' ', '')),
        TextEditingController(text: g.comment ?? ''),
      ),
  };
  bool _busy = false;

  @override
  void dispose() {
    for (final (p, c) in _values.values) {
      p.dispose();
      c.dispose();
    }
    super.dispose();
  }

  double? _parse(String v) => v.trim().isEmpty ? null : double.tryParse(v.trim().replaceAll(',', '.'));

  Future<void> _save(bool publishNow) async {
    setState(() => _busy = true);
    final api = ref.read(apiProvider).classroom;
    final id = widget.a.summary.id;
    try {
      for (final g in widget.row.grades) {
        final (p, c) = _values[g.userId]!;
        await guard(api.setGrade(id: id, userId: g.userId, body: GradeRequest(points: _parse(p.text), comment: c.text.trim().isEmpty ? null : c.text.trim())));
      }
      if (publishNow) await guard(api.publishGrades(id: id, body: PublishGradesRequest(userIds: [for (final g in widget.row.grades) g.userId])));
      widget.onDone();
      if (!mounted) return;
      Navigator.pop(context);
      showToast(context, publishNow ? 'Note publiée : l\'étudiant est prévenu.' : 'Note enregistrée en brouillon (invisible pour l\'étudiant).');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _reopen() async {
    if (!await confirmAction(context, 'Rouvrir ce rendu ?',
        text: 'La note repasse en brouillon (invisible pour l\'étudiant), qui pourra déposer une nouvelle version. Il est prévenu.', action: 'Rouvrir')) {
      return;
    }
    final r = widget.row;
    try {
      await guard(ref.read(apiProvider).classroom.reopenSubmission(id: widget.a.summary.id, body: ReopenRequest(userId: r.groupId != null ? null : r.userId, groupId: r.groupId)));
      widget.onDone();
      if (!mounted) return;
      Navigator.pop(context);
      showToast(context, 'Rendu rouvert : la note repasse en brouillon, l\'étudiant est prévenu.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final r = widget.row;
    final a = widget.a;
    final detail = r.submissionId != null ? ref.watch(_submissionProvider(r.submissionId!)) : null;
    final published = r.grades.any((g) => g.status == GradeStatus.publiee);
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: EdgeInsets.fromLTRB(Space.s4, 0, Space.s4, Space.s4 + MediaQuery.viewInsetsOf(context).bottom),
      child: SingleChildScrollView(
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(r.name, style: text.titleLarge),
          Row(children: [StatusBadge(r.status), const SizedBox(width: Space.s2), Text(r.lastSubmittedAt != null ? 'dernière version le ${formatExact(r.lastSubmittedAt!)}' : 'aucun rendu', style: text.bodySmall)]),
          if (detail != null)
            ...detail.when(
              loading: () => [const LinearProgressIndicator()],
              error: (e, _) => [ErrorBox(e)],
              data: (d) => [
                for (final v in d.versions) ...[
                  const SizedBox(height: Space.s2),
                  Text('Version ${v.number} · ${formatExact(v.submittedAt)} · ${v.submittedBy.name}${v.lateValue ? ' · en retard' : ''}', style: const TextStyle(fontWeight: FontWeight.w600)),
                  for (final f in v.files) FileRow(f),
                ],
              ],
            ),
          if (published && a.canEdit)
            Padding(
              padding: const EdgeInsets.only(top: Space.s2),
              child: Row(children: [
                Expanded(child: Text('Rendu noté : l\'étudiant ne peut plus déposer.', style: text.bodySmall)),
                TextButton(onPressed: _reopen, child: const Text('Rouvrir le rendu')),
              ]),
            ),
          if (r.grades.length > 1 && a.canEdit)
            Align(
              alignment: Alignment.centerLeft,
              child: TextButton(
                onPressed: () {
                  final (p0, c0) = _values[r.grades.first.userId]!;
                  for (final (p, c) in _values.values) {
                    p.text = p0.text;
                    c.text = c0.text;
                  }
                  setState(() {});
                },
                child: const Text('Même note pour tout le groupe'),
              ),
            ),
          for (final g in r.grades) ...[
            const Divider(),
            Text('${g.name}${g.leftCourse ? ' · a quitté le cours' : ''}${g.status == GradeStatus.publiee ? ' · publiée' : ''}', style: text.titleSmall),
            const SizedBox(height: Space.s2),
            TextField(
              controller: _values[g.userId]!.$1,
              enabled: a.canEdit,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: InputDecoration(labelText: 'Note / ${points(a.summary.maxPoints)}'),
            ),
            const SizedBox(height: Space.s2),
            TextField(
              controller: _values[g.userId]!.$2,
              enabled: a.canEdit,
              minLines: 2,
              maxLines: 5,
              maxLength: 2000,
              decoration: const InputDecoration(labelText: 'Commentaire (visible par l\'étudiant une fois publiée)'),
            ),
          ],
          if (a.canEdit)
            Wrap(spacing: Space.s2, children: [
              OutlinedButton(onPressed: _busy ? null : () => _save(false), child: const Text('Enregistrer en brouillon')),
              FilledButton(onPressed: _busy ? null : () => _save(true), child: const Text('Enregistrer et publier')),
            ]),
        ]),
      ),
    );
  }
}

class _TeacherGroups extends ConsumerStatefulWidget {
  const _TeacherGroups({required this.a});
  final AssignmentDetail a;

  @override
  ConsumerState<_TeacherGroups> createState() => _TeacherGroupsState();
}

class _TeacherGroupsState extends ConsumerState<_TeacherGroups> {
  final _picked = <String>{};

  String get _id => widget.a.summary.id;

  Future<void> _act(Future<GroupsView> Function(ClassroomClient api) call) async {
    try {
      await guard(call(ref.read(apiProvider).classroom));
      ref.invalidate(_groupsProvider(_id));
      ref.invalidate(_tableProvider(_id));
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final a = widget.a;
    final view = ref.watch(_groupsProvider(_id));
    final text = Theme.of(context).textTheme;
    return view.when(
      loading: () => const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 80)),
      error: (e, _) => Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e)),
      data: (v) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (v.groups.isEmpty)
          EmptyState(
            icon: Icons.group_outlined,
            title: 'Aucun groupe',
            text: a.formation == GroupFormation.etudiants ? 'Les étudiants forment leurs groupes avant la date de verrouillage.' : 'Composez les groupes ci-dessous.',
          ),
        for (final g in v.groups)
          ListTile(
            title: Text(g.name, style: const TextStyle(fontWeight: FontWeight.w600)),
            subtitle: Text('${g.members.map((p) => p.name).join(', ').ifEmptyText('vide')}${g.invited.isNotEmpty ? ' · invités : ${g.invited.map((p) => p.name).join(', ')}' : ''}'),
            trailing: a.canEdit
                ? IconButton(
                    tooltip: 'Supprimer',
                    icon: const Icon(Icons.delete_outline),
                    onPressed: () async {
                      if (!await confirmAction(context, 'Supprimer ${g.name} ?', action: 'Supprimer', danger: true)) return;
                      await _act((api) => api.deleteAssignmentGroup(id: _id, groupId: g.id));
                    },
                  )
                : null,
          ),
        Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, 0), child: Text('Sans groupe · ${v.withoutGroup.length}', style: text.titleMedium)),
        if (v.withoutGroup.isEmpty) Padding(padding: const EdgeInsets.symmetric(horizontal: Space.s4), child: Text('Tous les étudiants ont un groupe.', style: text.bodySmall)),
        for (final p in v.withoutGroup)
          CheckboxListTile(
            dense: true,
            controlAffinity: ListTileControlAffinity.leading,
            title: Text(p.name),
            value: _picked.contains(p.userId),
            onChanged: !a.canEdit || (!_picked.contains(p.userId) && _picked.length >= a.groupMax)
                ? null
                : (on) => setState(() => on == true ? _picked.add(p.userId) : _picked.remove(p.userId)),
          ),
        if (a.canEdit && v.withoutGroup.isNotEmpty)
          Padding(
            padding: const EdgeInsets.all(Space.s4),
            child: FilledButton(
              onPressed: _picked.isEmpty
                  ? null
                  : () {
                      final ids = _picked.toList();
                      setState(_picked.clear);
                      _act((api) => api.createAssignmentGroup(id: _id, body: CreateGroupRequest(name: null, memberIds: ids)));
                    },
              child: Text('Former un groupe (${_picked.length}/${a.groupMax})'),
            ),
          ),
      ]),
    );
  }
}

extension on String {
  String ifEmptyText(String other) => isEmpty ? other : this;
}

class _Extensions extends ConsumerStatefulWidget {
  const _Extensions({required this.t});
  final SubmissionTable t;

  @override
  ConsumerState<_Extensions> createState() => _ExtensionsState();
}

class _ExtensionsState extends ConsumerState<_Extensions> {
  String? _target;
  late DateTime _due = tunis(widget.t.assignment.summary.dueAt).add(const Duration(days: 2));

  Future<void> _act(Future<SubmissionTable> Function(ClassroomClient api) call, [String? done]) async {
    try {
      await guard(call(ref.read(apiProvider).classroom));
      ref.invalidate(_tableProvider(widget.t.assignment.summary.id));
      if (mounted && done != null) showToast(context, done);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = widget.t;
    final a = t.assignment;
    final id = a.summary.id;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (final e in t.extensions)
        ListTile(
          title: Text(e.name),
          subtitle: Text('jusqu\'au ${formatDue(e.dueAt)}'),
          trailing: a.canEdit ? IconButton(tooltip: 'Retirer', icon: const Icon(Icons.delete_outline), onPressed: () => _act((api) => api.removeExtension(id: id, extensionId: e.id))) : null,
        ),
      if (a.canEdit)
        _Card(title: 'Accorder une prolongation', children: [
          AppSelect<String>(
            label: a.summary.mode == SubmissionMode.groupe ? 'Groupe ou étudiant' : 'Étudiant',
            value: _target,
            items: [for (final r in t.rows.where((r) => !r.leftCourse)) (r.key, r.name)],
            onChanged: (v) => setState(() => _target = v),
          ),
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: const Icon(Icons.event_outlined),
            title: Text('Nouvelle date limite : ${DateFormat("EEE d MMM, HH:mm", 'fr_FR').format(_due)}'),
            subtitle: const Text('Heure de Tunis'),
            onTap: () async {
              final d = await _pickDateTime(context, _due);
              if (d != null) setState(() => _due = d);
            },
          ),
          FilledButton(
            onPressed: _target == null
                ? null
                : () {
                    final row = t.rows.firstWhere((r) => r.key == _target);
                    setState(() => _target = null);
                    _act((api) => api.grantExtension(id: id, body: ExtensionRequest(userId: row.userId, groupId: row.groupId, due: _tunisInput(_due))),
                        'Prolongation accordée : l\'étudiant est prévenu.');
                  },
            child: const Text('Accorder'),
          ),
        ]),
    ]);
  }
}

// ---------------------------------------------------------------- Créer / modifier un devoir

/// Nouveau devoir ou modifier (comme le site) : titre, énoncé, pièces jointes, date limite, barème, retards,
/// individuel ou en groupe (taille, qui forme les groupes, verrouillage), moyenne visible.
class AssignmentFormPage extends ConsumerStatefulWidget {
  const AssignmentFormPage({super.key, required this.courseId, this.editId});
  final String courseId;
  final String? editId;

  @override
  ConsumerState<AssignmentFormPage> createState() => _AssignmentFormPageState();
}

class _AssignmentFormPageState extends ConsumerState<AssignmentFormPage> {
  final _title = TextEditingController(), _statement = TextEditingController(), _max = TextEditingController(text: '20');
  late DateTime _due = () {
    final d = tunis(DateTime.now()).add(const Duration(days: 7));
    return DateTime(d.year, d.month, d.day, 23, 59);
  }();
  DateTime? _lock;
  SubmissionMode _mode = SubmissionMode.individuel;
  int _groupMin = 2, _groupMax = 2;
  GroupFormation _formation = GroupFormation.enseignant;
  LatePolicy _late = LatePolicy.acceptesEnRetard;
  bool _showAverage = false, _busy = false, _prefilled = false;
  final _attachments = <CourseFileDto>[];
  Object? _error;

  @override
  void dispose() {
    _title.dispose();
    _statement.dispose();
    _max.dispose();
    super.dispose();
  }

  void _prefill(AssignmentDetail a) {
    if (_prefilled) return;
    _prefilled = true;
    final s = a.summary;
    _title.text = s.title;
    _statement.text = a.statement;
    _due = tunis(s.dueAt);
    _max.text = points(s.maxPoints);
    _mode = s.mode;
    if (s.mode == SubmissionMode.groupe) {
      _groupMin = a.groupMin;
      _groupMax = a.groupMax;
    }
    _formation = a.formation;
    if (a.groupsLockAt != null) _lock = tunis(a.groupsLockAt!);
    _late = s.latePolicy;
    _showAverage = a.showAverage;
    _attachments.addAll(a.attachments);
  }

  Future<void> _save() async {
    final max = double.tryParse(_max.text.trim().replaceAll(',', '.'));
    if (_title.text.trim().isEmpty || max == null) return showToast(context, 'Indiquez le titre et le barème.');
    if (_mode == SubmissionMode.groupe && _formation == GroupFormation.etudiants && _lock == null) return showToast(context, 'Indiquez la date de verrouillage des groupes.');
    setState(() {
      _busy = true;
      _error = null;
    });
    final body = AssignmentRequest(
      title: _title.text.trim(),
      statement: _statement.text.trim(),
      due: _tunisInput(_due),
      maxPoints: max,
      mode: _mode,
      groupMin: _mode == SubmissionMode.groupe ? _groupMin : null,
      groupMax: _mode == SubmissionMode.groupe ? _groupMax : null,
      formation: _mode == SubmissionMode.groupe ? _formation : null,
      groupsLock: _mode == SubmissionMode.groupe && _formation == GroupFormation.etudiants ? _tunisInput(_lock!) : null,
      latePolicy: _late,
      showAverage: _showAverage,
      attachmentIds: [for (final f in _attachments) f.id],
    );
    try {
      final api = ref.read(apiProvider).classroom;
      final d = await guard(widget.editId == null ? api.createAssignment(id: widget.courseId, body: body) : api.updateAssignment(id: widget.editId!, body: body));
      ref.invalidate(courseAssignmentsProvider(widget.courseId));
      if (!mounted) return;
      showToast(context, widget.editId == null ? 'Devoir publié : les étudiants sont prévenus, rappel 24 h avant la date limite.' : 'Devoir enregistré (statuts et rappel recalculés).');
      context.pushReplacement('/cours/${widget.courseId}/devoirs/${d.summary.id}');
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _delete() async {
    if (!await confirmAction(context, 'Supprimer ce devoir ?', text: 'Impossible s\'il a déjà des rendus ou des notes.', action: 'Supprimer', danger: true)) return;
    try {
      await guard(ref.read(apiProvider).classroom.deleteAssignment(id: widget.editId!));
      ref.invalidate(courseAssignmentsProvider(widget.courseId));
      if (!mounted) return;
      showToast(context, 'Devoir supprimé.');
      context.go('/cours/${widget.courseId}');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    if (widget.editId case final id?) {
      final existing = ref.watch(assignmentProvider(id));
      if (existing.value case final a?) {
        _prefill(a);
      } else {
        return Scaffold(appBar: AppBar(title: const Text('Modifier le devoir')), body: AsyncView(value: existing, onRetry: () => ref.invalidate(assignmentProvider(id)), builder: (_) => const SizedBox.shrink()));
      }
    }
    final text = Theme.of(context).textTheme;
    final fmt = DateFormat("EEE d MMM y, HH:mm", 'fr_FR');
    return Scaffold(
      appBar: AppBar(title: Text(widget.editId == null ? 'Nouveau devoir' : 'Modifier le devoir')),
      body: ListView(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7), children: [
        AppTextField(label: 'Titre', controller: _title, hint: 'TP 3 : filtres actifs', textCapitalization: TextCapitalization.sentences),
        const SizedBox(height: Space.s3),
        TextField(controller: _statement, minLines: 4, maxLines: 14, maxLength: 10000, decoration: const InputDecoration(labelText: 'Énoncé', hintText: '**Gras**, listes et liens possibles.')),
        Text('Pièces jointes', style: text.titleSmall),
        for (final f in _attachments) FileRow(f, onRemove: () => setState(() => _attachments.remove(f))),
        FileUploader(courseId: widget.courseId, purpose: FilePurpose.pieceJointe, label: 'Ajouter une pièce jointe', onUploaded: (f) => setState(() => _attachments.add(f))),
        const SizedBox(height: Space.s3),
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.event_outlined),
          title: Text('Date limite : ${fmt.format(_due)}'),
          subtitle: const Text('Heure de Tunis'),
          onTap: () async {
            final d = await _pickDateTime(context, _due);
            if (d != null) setState(() => _due = d);
          },
        ),
        AppTextField(label: 'Barème (points)', controller: _max, keyboardType: const TextInputType.numberWithOptions(decimal: true)),
        const SizedBox(height: Space.s3),
        Text('Retards', style: text.titleSmall),
        RadioGroup<LatePolicy>(
          groupValue: _late,
          onChanged: (v) => setState(() => _late = v ?? _late),
          child: const Column(children: [
            RadioListTile(contentPadding: EdgeInsets.zero, value: LatePolicy.acceptesEnRetard, title: Text('Acceptés et marqués « en retard »')),
            RadioListTile(contentPadding: EdgeInsets.zero, value: LatePolicy.refuses, title: Text('Refusés après la date limite')),
          ]),
        ),
        Text('Rendu', style: text.titleSmall),
        RadioGroup<SubmissionMode>(
          groupValue: _mode,
          onChanged: (v) => setState(() => _mode = v ?? _mode),
          child: const Column(children: [
            RadioListTile(contentPadding: EdgeInsets.zero, value: SubmissionMode.individuel, title: Text('Individuel')),
            RadioListTile(contentPadding: EdgeInsets.zero, value: SubmissionMode.groupe, title: Text('En groupe (binômes, trinômes…)')),
          ]),
        ),
        if (_mode == SubmissionMode.groupe) ...[
          Row(children: [
            Expanded(
              child: AppSelect<int>(label: 'Taille minimale', value: _groupMin, items: [for (var i = 2; i <= 6; i++) (i, '$i')], onChanged: (v) => setState(() {
                _groupMin = v ?? 2;
                if (_groupMax < _groupMin) _groupMax = _groupMin;
              })),
            ),
            const SizedBox(width: Space.s3),
            Expanded(
              child: AppSelect<int>(label: 'Taille maximale', value: _groupMax, items: [for (var i = _groupMin; i <= 6; i++) (i, '$i')], onChanged: (v) => setState(() => _groupMax = v ?? _groupMin)),
            ),
          ]),
          const SizedBox(height: Space.s2),
          Text('Qui forme les groupes ?', style: text.titleSmall),
          RadioGroup<GroupFormation>(
            groupValue: _formation,
            onChanged: (v) => setState(() => _formation = v ?? _formation),
            child: const Column(children: [
              RadioListTile(contentPadding: EdgeInsets.zero, value: GroupFormation.enseignant, title: Text('L\'enseignant')),
              RadioListTile(contentPadding: EdgeInsets.zero, value: GroupFormation.etudiants, title: Text('Les étudiants, avant une date')),
            ]),
          ),
          if (_formation == GroupFormation.etudiants)
            ListTile(
              contentPadding: EdgeInsets.zero,
              leading: const Icon(Icons.lock_clock_outlined),
              title: Text(_lock == null ? 'Choisir la date de verrouillage des groupes' : 'Verrouillage : ${fmt.format(_lock!)}'),
              subtitle: const Text('Heure de Tunis'),
              onTap: () async {
                final d = await _pickDateTime(context, _lock ?? _due.subtract(const Duration(days: 3)));
                if (d != null) setState(() => _lock = d);
              },
            ),
        ],
        CheckboxListTile(
          contentPadding: EdgeInsets.zero,
          controlAffinity: ListTileControlAffinity.leading,
          title: const Text('Montrer la moyenne aux étudiants'),
          subtitle: const Text('À partir de 5 notes publiées ; jamais de classement.'),
          value: _showAverage,
          onChanged: (v) => setState(() => _showAverage = v ?? false),
        ),
        const SizedBox(height: Space.s3),
        if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
        FilledButton(onPressed: _busy ? null : _save, child: Text(widget.editId == null ? 'Publier le devoir' : 'Enregistrer')),
        if (widget.editId != null) TextButton(onPressed: _delete, child: Text('Supprimer', style: TextStyle(color: context.tokens.danger))),
      ]),
    );
  }
}
