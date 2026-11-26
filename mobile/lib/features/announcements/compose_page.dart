import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/upload.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../auth/group_picker.dart' show groupTreeProvider;
import '../home/feed_cards.dart' show AnnouncementCard;
import '../home/feed_controller.dart' show feedProvider;
import '../resources/resources_pages.dart' show typeLabels;

const categoryLabels = {
  AnnouncementCategory.information: 'Information',
  AnnouncementCategory.examen: 'Examen',
  AnnouncementCategory.changementEmploiDuTemps: 'Changement d\'emploi du temps',
  AnnouncementCategory.absence: 'Absence',
  AnnouncementCategory.evenement: 'Événement',
};

const _kindLabels = {
  TargetKind.fac: 'Toute la fac',
  TargetKind.filiere: 'Une filière',
  TargetKind.niveau: 'Un niveau',
  TargetKind.section: 'Une section',
  TargetKind.td: 'Un groupe de TD',
  TargetKind.classe: 'Une classe',
};

const _maxFiles = 10;

final publishOptionsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).announcements.getPublishOptions()));
final _existingProvider = FutureProvider.autoDispose.family<AnnouncementDetail, String>((ref, id) => guard(ref.read(apiProvider).announcements.getAnnouncement(id: id)));
final myAnnouncementsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).announcements.getMyAnnouncements()));
final _expiredProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).announcements.getExpiredAnnouncements()));

/// Fin de journée (23 h 59, heure de Tunis, UTC+1 sans heure d'été) — comme le site.
DateTime _endOfDayTunis(DateTime day) => DateTime.utc(day.year, day.month, day.day, 22, 59);
DateTime _dayTunis(DateTime at) {
  final t = at.toUtc().add(const Duration(hours: 1));
  return DateTime(t.year, t.month, t.day);
}

typedef _Target = ({TargetKind kind, String? program, int? level, String? section, int? td, String? groupId, String label});

_Target _fromDto(TargetDto t) => (kind: t.kind, program: t.program, level: t.level, section: t.section, td: t.td, groupId: t.groupId, label: t.label);
bool _same(_Target a, _Target b) =>
    a.kind == b.kind && a.program == b.program && a.level == b.level && a.section == b.section && a.td == b.td && a.groupId == b.groupId;

/// Publier (ou modifier) une annonce, comme le site : contenu, catégorie, cibles, pièces jointes, ressources,
/// options (importante et épinglée, retrait du fil à une date, commentaires).
class AnnouncementComposePage extends ConsumerStatefulWidget {
  const AnnouncementComposePage({super.key, this.editId});
  final String? editId;

  @override
  ConsumerState<AnnouncementComposePage> createState() => _AnnouncementComposePageState();
}

class _AnnouncementComposePageState extends ConsumerState<AnnouncementComposePage> {
  final _title = TextEditingController(), _body = TextEditingController();
  AnnouncementCategory _category = AnnouncementCategory.information;
  final _targets = <_Target>[];
  final _files = <({String id, String name, String label})>[];
  final _resources = <({String id, String title, String subtitle})>[];
  bool _important = false, _expires = false, _comments = true, _busy = false, _prefilled = false, _tried = false;
  DateTime _pinnedUntil = DateTime.now().add(const Duration(days: 7)), _expiresAt = DateTime.now().add(const Duration(days: 14));
  double? _progress;
  Object? _error;

  @override
  void dispose() {
    _title.dispose();
    _body.dispose();
    super.dispose();
  }

  void _prefill(AnnouncementDetail d) {
    if (_prefilled) return;
    _prefilled = true;
    final a = d.announcement;
    _title.text = a.title;
    _body.text = d.body;
    _category = a.category;
    _targets.addAll(d.targetDetails.map(_fromDto));
    _files.addAll([for (final f in d.attachments) (id: f.id, name: f.name, label: _fileLabel(f.kind, f.sizeBytes, f.pageCount))]);
    _resources.addAll([
      for (final r in d.resources) (id: r.id, title: r.title, subtitle: '${typeLabels[ResourceType.fromJson(r.type)] ?? r.type} · ${r.subjectName}'),
    ]);
    _important = a.isImportant && a.pinnedUntil != null;
    if (a.pinnedUntil != null) _pinnedUntil = _dayTunis(a.pinnedUntil!);
    _expires = a.expiresAt != null;
    if (a.expiresAt != null) _expiresAt = _dayTunis(a.expiresAt!);
    _comments = d.commentsEnabled;
  }

  static String _fileLabel(FileKind kind, int size, int? pages) =>
      [(kind.json as String? ?? '').toUpperCase(), formatBytes(size), if (pages != null) '$pages p.'].join(' · ');

  String? _reason(PublishOptions o) {
    if (_title.text.trim().length < 3) return 'Ajoutez un titre (3 caractères au moins).';
    if (_body.text.trim().isEmpty) return 'Écrivez le texte de l\'annonce.';
    if (_targets.isEmpty) return 'Choisissez au moins une cible.';
    if (_pinBlocked(o)) return 'Une seule annonce épinglée à la fois pour un délégué.';
    return null;
  }

  bool _pinBlocked(PublishOptions o) =>
      _important && o.maxActivePins != null && o.activePins >= o.maxActivePins! && !(widget.editId != null && _wasPinned);
  bool _wasPinned = false;

  Future<void> _addFiles() async {
    if (_files.length >= _maxFiles) return showToast(context, '$_maxFiles fichiers au plus.');
    final LocalFile? file;
    try {
      file = await pickDocument();
    } catch (_) {
      if (mounted) showToast(context, 'Impossible d\'ouvrir les fichiers : autorisez l\'accès dans les réglages du téléphone.');
      return;
    }
    if (file == null || !mounted) return;
    setState(() => _progress = 0);
    try {
      final json = await uploadFiles(ref.read(dioProvider), '/api/announcements/files', [file], onProgress: (p) {
        if (mounted) setState(() => _progress = p);
      });
      final r = UploadedAttachmentResponse.fromJson(json);
      if (mounted) setState(() => _files.add((id: r.fileId, name: r.name, label: _fileLabel(r.kind, r.sizeBytes, r.pageCount))));
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _progress = null);
    }
  }

  Future<void> _addResource() async {
    final mine = await guard(ref.read(apiProvider).resources.getMyResources()).catchError((Object e) {
      if (mounted) showToast(context, e.toString());
      return <ResourceListItem>[];
    });
    if (!mounted) return;
    final items = mine.where((r) => r.status == ResourceStatus.visible && !_resources.any((x) => x.id == r.id)).toList();
    final chosen = await showModalBottomSheet<ResourceListItem>(
      context: context,
      showDragHandle: true,
      builder: (sheet) => SafeArea(
        child: ListView(shrinkWrap: true, children: [
          Padding(padding: const EdgeInsets.fromLTRB(Space.s5, 0, Space.s5, Space.s2), child: Text('Joindre une de mes ressources', style: Theme.of(sheet).textTheme.titleLarge)),
          if (items.isEmpty) const EmptyState(icon: Icons.menu_book_outlined, title: 'Aucune ressource à joindre', text: 'Déposez d\'abord une ressource.'),
          for (final r in items)
            ListTile(title: Text(r.title), subtitle: Text('${typeLabels[r.type] ?? ''} · ${r.subjectName}'), onTap: () => Navigator.pop(sheet, r)),
        ]),
      ),
    );
    if (chosen != null && mounted) {
      setState(() => _resources.add((id: chosen.id, title: chosen.title, subtitle: '${typeLabels[chosen.type] ?? ''} · ${chosen.subjectName}')));
    }
  }

  Future<void> _pickDate({required bool pin}) async {
    final now = DateTime.now();
    final picked = await showDatePicker(
      context: context,
      initialDate: pin ? _pinnedUntil : _expiresAt,
      firstDate: DateTime(now.year, now.month, now.day),
      lastDate: pin ? now.add(const Duration(days: 30)) : now.add(const Duration(days: 365)),
    );
    if (picked != null) setState(() => pin ? _pinnedUntil = picked : _expiresAt = picked);
  }

  Future<void> _save(PublishOptions o) async {
    setState(() => _tried = true);
    final reason = _reason(o);
    if (reason != null) return showToast(context, reason);
    setState(() {
      _busy = true;
      _error = null;
    });
    final body = AnnouncementRequest(
      title: _title.text.trim(),
      body: _body.text.trim(),
      category: _category,
      targets: [for (final t in _targets) TargetRequest(kind: t.kind, program: t.program, level: t.level, section: t.section, td: t.td, groupId: t.groupId)],
      fileIds: [for (final f in _files) f.id],
      isImportant: _important,
      pinnedUntil: _important ? _endOfDayTunis(_pinnedUntil) : null,
      expiresAt: _expires ? _endOfDayTunis(_expiresAt) : null,
      commentsEnabled: _comments,
      resourceIds: [for (final r in _resources) r.id],
    );
    try {
      final api = ref.read(apiProvider).announcements;
      final d = await guard(widget.editId == null ? api.createAnnouncement(body: body) : api.updateAnnouncement(id: widget.editId!, body: body));
      ref.invalidate(feedProvider);
      ref.invalidate(myAnnouncementsProvider);
      if (!mounted) return;
      showToast(context, widget.editId == null ? 'Annonce publiée.' : 'Annonce modifiée.');
      context.pushReplacement('/annonces/${d.announcement.id}');
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final options = ref.watch(publishOptionsProvider);
    final editing = widget.editId != null;
    if (editing) {
      final existing = ref.watch(_existingProvider(widget.editId!));
      if (existing.value case final d?) {
        _wasPinned = d.announcement.isPinned;
        _prefill(d);
      } else {
        return Scaffold(
          appBar: AppBar(title: const Text('Modifier l\'annonce')),
          body: AsyncView(value: existing, onRetry: () => ref.invalidate(_existingProvider(widget.editId!)), builder: (_) => const SizedBox.shrink()),
        );
      }
    }
    return Scaffold(
      appBar: AppBar(title: Text(editing ? 'Modifier l\'annonce' : 'Publier une annonce')),
      body: AsyncView(
        value: options,
        onRetry: () => ref.invalidate(publishOptionsProvider),
        builder: (o) => !o.canPublish
            ? const EmptyState(
                icon: Icons.campaign_outlined,
                title: 'Annonces réservées',
                text: 'Les annonces sont publiées par l\'administration, les enseignants et les délégués. Vous pouvez commenter celles qui vous concernent.',
              )
            : _form(context, o, editing),
      ),
    );
  }

  Widget _form(BuildContext context, PublishOptions o, bool editing) {
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    final user = ref.watch(currentUserProvider);
    final now = DateTime.now();
    final preview = AnnouncementSummary(
      id: 'apercu',
      title: _title.text.trim().isEmpty ? 'Titre de l\'annonce' : _title.text.trim(),
      excerpt: _body.text.trim().isEmpty ? 'Le texte de l\'annonce apparaîtra ici.' : _body.text.trim().replaceAll('**', ''),
      category: _category,
      authorName: user.fullName,
      authorRole: AuthorRole.fromJson(user.role == UserRole.etudiant ? 'Delegue' : user.role.json),
      targets: _targets.isEmpty ? const ['Aucune cible'] : [for (final x in _targets) x.label],
      isImportant: _important,
      isPinned: _important,
      pinnedUntil: _important ? _endOfDayTunis(_pinnedUntil) : null,
      expiresAt: _expires ? _endOfDayTunis(_expiresAt) : null,
      isExpired: false,
      createdAt: now,
      editedAt: editing ? now : null,
      attachmentCount: _files.length,
      commentCount: 0,
      status: AnnouncementStatus.visible,
      isMine: true,
      isNew: false,
      lastCommentAt: null,
    );
    void rebuild(_) => setState(() {});
    return ListView(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7), children: [
      if (editing) ...[Text('La version actuelle sera gardée dans l\'historique, visible par les lecteurs.', style: text.bodySmall), const SizedBox(height: Space.s3)],
      _Section(1, 'Contenu'),
      AppTextField(
        label: 'Titre',
        controller: _title,
        textCapitalization: TextCapitalization.sentences,
        hint: 'Ex. : TP de chimie déplacé à jeudi',
        onChanged: rebuild,
        error: _tried && _title.text.trim().length < 3 ? 'Ajoutez un titre (3 caractères au moins).' : null,
      ),
      const SizedBox(height: Space.s3),
      TextField(
        controller: _body,
        minLines: 6,
        maxLines: 16,
        maxLength: 5000,
        textCapitalization: TextCapitalization.sentences,
        onChanged: rebuild,
        decoration: InputDecoration(
          labelText: 'Texte',
          hintText: 'Bonjour à tous, …',
          helperText: '**gras** et listes « - » comme sur le site.',
          errorText: _tried && _body.text.trim().isEmpty ? 'Écrivez le texte de l\'annonce.' : null,
        ),
      ),
      _Section(2, 'Catégorie'),
      Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
        for (final e in categoryLabels.entries) ChoiceChip(label: Text(e.value), selected: _category == e.key, onSelected: (_) => setState(() => _category = e.key)),
      ]),
      _Section(3, 'Qui doit la voir ?'),
      Text(o.anyTarget ? 'Ajoutez une ou plusieurs cibles : filière, niveau, section, TD ou classe.' : 'En tant que délégué, vous publiez pour votre classe, votre TD, votre section ou votre niveau.',
          style: text.bodySmall),
      const SizedBox(height: Space.s2),
      if (o.anyTarget) ...[
        for (final x in _targets)
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: const Icon(Icons.groups_outlined),
            title: Text(x.label),
            trailing: IconButton(tooltip: 'Retirer', icon: const Icon(Icons.close), onPressed: () => setState(() => _targets.remove(x))),
          ),
        _TargetPicker(canTargetFac: o.canTargetFac, onAdd: (x) => setState(() => _targets.any((y) => _same(x, y)) || _targets.length >= 20 ? null : _targets.add(x))),
      ] else
        for (final s in o.suggested)
          CheckboxListTile(
            contentPadding: EdgeInsets.zero,
            controlAffinity: ListTileControlAffinity.leading,
            title: Text(_kindLabels[s.kind]!.replaceFirst(RegExp(r'^Une? '), '').replaceFirstMapped(RegExp(r'^.'), (m) => m[0]!.toUpperCase())),
            subtitle: Text(s.label),
            value: _targets.any((x) => _same(x, _fromDto(s))),
            onChanged: (on) => setState(() => on == true ? _targets.add(_fromDto(s)) : _targets.removeWhere((x) => _same(x, _fromDto(s)))),
          ),
      if (_tried && _targets.isEmpty) Text('Choisissez au moins une cible.', style: TextStyle(color: t.danger)),
      _Section(4, 'Pièces jointes'),
      Text('Facultatif · $_maxFiles fichiers au plus · PDF, JPG, PNG, DOCX, PPTX · 20 Mo chacun', style: text.bodySmall),
      for (final f in _files)
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.insert_drive_file_outlined),
          title: Text(f.name, maxLines: 1, overflow: TextOverflow.ellipsis),
          subtitle: Text(f.label),
          trailing: IconButton(tooltip: 'Retirer', icon: const Icon(Icons.close), onPressed: () => setState(() => _files.remove(f))),
        ),
      for (final r in _resources)
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: Icon(Icons.menu_book_outlined, color: t.mintInk),
          title: Text(r.title, maxLines: 1, overflow: TextOverflow.ellipsis),
          subtitle: Text(r.subtitle),
          trailing: IconButton(tooltip: 'Retirer', icon: const Icon(Icons.close), onPressed: () => setState(() => _resources.remove(r))),
        ),
      if (_progress != null) Padding(padding: const EdgeInsets.symmetric(vertical: Space.s2), child: LinearProgressIndicator(value: _progress! < 1 ? _progress : null)),
      const SizedBox(height: Space.s2),
      Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
        OutlinedButton.icon(onPressed: _progress != null ? null : _addFiles, icon: const Icon(Icons.attach_file, size: 18), label: const Text('Ajouter un fichier')),
        OutlinedButton.icon(onPressed: _addResource, icon: const Icon(Icons.menu_book_outlined, size: 18), label: const Text('Joindre une ressource')),
      ]),
      _Section(5, 'Options'),
      SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: const Text('Important'),
        subtitle: const Text('Épinglée en haut du fil jusqu\'à une date choisie (30 jours au plus).'),
        value: _important,
        onChanged: (v) => setState(() => _important = v),
      ),
      if (_important)
        ListTile(
          contentPadding: const EdgeInsets.only(left: Space.s4),
          leading: const Icon(Icons.push_pin_outlined),
          title: Text('Épinglée jusqu\'au ${formatDate(_pinnedUntil)}'),
          trailing: const Icon(Icons.edit_calendar_outlined),
          onTap: () => _pickDate(pin: true),
        ),
      if (_pinBlocked(o))
        const NoticeBox('Vous avez déjà une annonce épinglée. Un délégué ne peut en épingler qu\'une à la fois : retirez l\'option « Important » de l\'autre annonce.',
            success: false),
      SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: const Text('Retirer du fil après une date'),
        subtitle: const Text('L\'annonce reste consultable par son lien.'),
        value: _expires,
        onChanged: (v) => setState(() => _expires = v),
      ),
      if (_expires)
        ListTile(
          contentPadding: const EdgeInsets.only(left: Space.s4),
          leading: const Icon(Icons.event_busy_outlined),
          title: Text('Disparaît du fil après le ${formatDate(_expiresAt)}'),
          trailing: const Icon(Icons.edit_calendar_outlined),
          onTap: () => _pickDate(pin: false),
        ),
      SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: const Text('Autoriser les commentaires'),
        subtitle: const Text('Vous pourrez les désactiver plus tard.'),
        value: _comments,
        onChanged: (v) => setState(() => _comments = v),
      ),
      const SizedBox(height: Space.s3),
      Text('Aperçu dans le fil', style: text.titleMedium),
      const SizedBox(height: Space.s2),
      IgnorePointer(child: AnnouncementCard(preview)),
      const SizedBox(height: Space.s4),
      if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
      FilledButton(
        onPressed: _busy || _progress != null ? null : () => _save(o),
        child: _busy ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2)) : Text(editing ? 'Enregistrer' : 'Publier'),
      ),
    ]);
  }
}

class _Section extends StatelessWidget {
  const _Section(this.step, this.title);
  final int step;
  final String title;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Padding(
      padding: const EdgeInsets.only(top: Space.s5, bottom: Space.s2),
      child: Row(children: [
        CircleAvatar(radius: 12, backgroundColor: t.accent, child: Text('$step', style: TextStyle(color: t.onAccent, fontSize: 12, fontWeight: FontWeight.w700))),
        const SizedBox(width: Space.s2),
        Text(title, style: Theme.of(context).textTheme.titleMedium),
      ]),
    );
  }
}

/// Enseignant / administration : portée, puis filière, niveau, section, TD ou classe (arbre des classes).
class _TargetPicker extends ConsumerStatefulWidget {
  const _TargetPicker({required this.canTargetFac, required this.onAdd});
  final bool canTargetFac;
  final ValueChanged<_Target> onAdd;

  @override
  ConsumerState<_TargetPicker> createState() => _TargetPickerState();
}

class _TargetPickerState extends ConsumerState<_TargetPicker> {
  TargetKind _kind = TargetKind.niveau;
  String? _program, _section, _groupId;
  int? _level, _td;

  @override
  Widget build(BuildContext context) {
    final tree = ref.watch(groupTreeProvider);
    return tree.when(
      loading: () => const LinearProgressIndicator(),
      error: (e, _) => ErrorBox(e, onRetry: () => ref.invalidate(groupTreeProvider)),
      data: (data) {
        final programs = data.programs;
        final kinds = [for (final k in _kindLabels.keys) if (k != TargetKind.fac || widget.canTargetFac) k];
        final p = programs.where((x) => x.program == _program).firstOrNull ?? programs.firstOrNull;
        final l = p?.levels.where((x) => x.level == _level).firstOrNull ?? p?.levels.firstOrNull;
        final sections = {for (final td in l?.tds ?? const <GroupTreeTd>[]) ?td.section}.toList();
        final tds = (l?.tds ?? const <GroupTreeTd>[]).where((x) => x.td != null).toList();
        final classes = [for (final td in l?.tds ?? const <GroupTreeTd>[]) ...td.tps];
        final s = sections.contains(_section) ? _section : sections.firstOrNull;
        final tdValue = tds.any((x) => x.td == _td) ? _td : tds.firstOrNull?.td;
        final g = classes.where((c) => c.groupId == _groupId).firstOrNull ?? classes.firstOrNull;

        _Target? build() {
          _Target make(String label, {String? program, int? level, String? section, int? td, String? groupId}) =>
              (kind: _kind, program: program, level: level, section: section, td: td, groupId: groupId, label: label);
          if (_kind == TargetKind.fac) return make('Toute la fac');
          if (p == null) return null;
          if (_kind == TargetKind.filiere) return make(p.program, program: p.program);
          if (l == null) return null;
          return switch (_kind) {
            TargetKind.niveau => make('${p.program} ${l.level}', program: p.program, level: l.level),
            TargetKind.section => s == null ? null : make('${p.program} ${l.level} · Section $s', program: p.program, level: l.level, section: s),
            TargetKind.td => tdValue == null ? null : make('${p.program} ${l.level} · TD $tdValue', program: p.program, level: l.level, td: tdValue),
            _ => g == null ? null : make(g.fullName, groupId: g.groupId),
          };
        }

        final candidate = build();
        return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          AppSelect<TargetKind>(
            label: 'Portée',
            value: kinds.contains(_kind) ? _kind : kinds.first,
            items: [for (final k in kinds) (k, _kindLabels[k]!)],
            onChanged: (v) => setState(() => _kind = v ?? _kind),
          ),
          if (_kind != TargetKind.fac) ...[
            const SizedBox(height: Space.s2),
            AppSelect<String>(
              label: 'Filière',
              value: p?.program,
              items: [for (final x in programs) (x.program, x.name != x.program ? '${x.program} · ${x.name}' : x.program)],
              onChanged: (v) => setState(() {
                _program = v;
                _level = null;
              }),
            ),
          ],
          if (_kind != TargetKind.fac && _kind != TargetKind.filiere) ...[
            const SizedBox(height: Space.s2),
            AppSelect<int>(
              label: 'Niveau',
              value: l?.level,
              items: [for (final x in p?.levels ?? const <GroupTreeLevel>[]) (x.level, '${x.level}${x.level == 1 ? 're' : 'e'} année')],
              onChanged: (v) => setState(() => _level = v),
            ),
          ],
          if (_kind == TargetKind.section) ...[
            const SizedBox(height: Space.s2),
            if (sections.isEmpty)
              const Text('Pas de section à ce niveau.')
            else
              AppSelect<String>(label: 'Section', value: s, items: [for (final x in sections) (x, x)], onChanged: (v) => setState(() => _section = v)),
          ],
          if (_kind == TargetKind.td) ...[
            const SizedBox(height: Space.s2),
            if (tds.isEmpty)
              const Text('Pas de groupe de TD à ce niveau.')
            else
              AppSelect<int>(
                label: 'Groupe de TD',
                value: tdValue,
                items: [for (final x in tds) (x.td!, 'TD ${x.td}${x.section != null ? ' (section ${x.section})' : ''}')],
                onChanged: (v) => setState(() => _td = v),
              ),
          ],
          if (_kind == TargetKind.classe) ...[
            const SizedBox(height: Space.s2),
            AppSelect<String>(label: 'Classe', value: g?.groupId, items: [for (final c in classes) (c.groupId, c.fullName)], onChanged: (v) => setState(() => _groupId = v)),
          ],
          const SizedBox(height: Space.s2),
          Align(
            alignment: Alignment.centerLeft,
            child: OutlinedButton.icon(onPressed: candidate == null ? null : () => widget.onAdd(candidate), icon: const Icon(Icons.add, size: 18), label: const Text('Ajouter')),
          ),
        ]);
      },
    );
  }
}

/// Mes annonces (ou les annonces expirées) : liste ; un appui ouvre l'annonce.
class AnnouncementListPage extends ConsumerWidget {
  const AnnouncementListPage({super.key, required this.expired});
  final bool expired;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = expired ? _expiredProvider : myAnnouncementsProvider;
    final list = ref.watch(provider);
    return Scaffold(
      appBar: AppBar(
        title: Text(expired ? 'Annonces expirées' : 'Mes annonces'),
        actions: [if (!expired) TextButton(onPressed: () => context.push('/annonces/expirees'), child: const Text('Expirées'))],
      ),
      floatingActionButton: expired
          ? null
          : FloatingActionButton.extended(
              onPressed: () => context.push('/annonces/nouvelle').then((_) => ref.invalidate(myAnnouncementsProvider)),
              icon: const Icon(Icons.campaign_outlined),
              label: const Text('Publier'),
            ),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(provider.future),
        child: AsyncView(
          value: list,
          onRetry: () => ref.invalidate(provider),
          builder: (items) => items.isEmpty
              ? ListView(children: [
                  EmptyState(
                    icon: Icons.campaign_outlined,
                    title: expired ? 'Aucune annonce expirée' : 'Aucune annonce publiée',
                    text: expired ? 'Les annonces retirées du fil après leur date apparaissent ici.' : 'Vos annonces apparaîtront ici.',
                  ),
                ])
              : ListView(padding: const EdgeInsets.only(bottom: 96), children: [
                  for (final a in items) Padding(padding: const EdgeInsets.only(bottom: Space.s2), child: AnnouncementCard(a)),
                ]),
        ),
      ),
    );
  }
}
