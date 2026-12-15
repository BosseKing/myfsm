import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_error.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/upload.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../home/feed_cards.dart' show levelLabel;
import 'resources_pages.dart' show typeLabels, ResourceRow;

typedef _Scope = ({String? program, int? level});

final _catalogProvider = FutureProvider.autoDispose.family<ResourceCatalogResponse, _Scope>(
    (ref, s) => guard(ref.read(apiProvider).resources.getResourceCatalog(program: s.program, level: s.level)));
final _editProvider = FutureProvider.autoDispose.family<ResourceDetail, String>((ref, id) => guard(ref.read(apiProvider).resources.getResource(id: id)));
final _quotaProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).resources.getResourceQuota()));

/// Déposer une ressource depuis le téléphone (comme le site) : 1. le fichier (document, ou jusqu'à 20 photos
/// assemblées en un PDF dans l'ordre), 2. les informations (matière, type, titre…), puis les règles.
class ResourceDepositPage extends ConsumerStatefulWidget {
  const ResourceDepositPage({super.key, this.subject, this.program, this.level, this.editId});
  final String? subject, program;

  /// Modifier une de mes ressources (informations seulement : le fichier ne change pas).
  final String? editId;
  final int? level;

  @override
  ConsumerState<ResourceDepositPage> createState() => _ResourceDepositPageState();
}

class _ResourceDepositPageState extends ConsumerState<ResourceDepositPage> {
  static const maxPhotos = 20;

  // Étape 1 : fichier
  final _photos = <LocalFile>[];
  LocalFile? _document;
  UploadedFileResponse? _uploaded;
  double? _progress;
  Object? _uploadError;

  // Étape 2 : informations
  final _title = TextEditingController();
  final _description = TextEditingController();
  final _examYear = TextEditingController();
  String? _subject;
  ResourceType _type = ResourceType.cours;
  ExamSession _session = ExamSession.principale;
  bool _anonymous = false, _rules = false, _tried = false, _busy = false, _prefilled = false;
  Object? _saveError;

  @override
  void initState() {
    super.initState();
    _subject = widget.subject;
  }

  @override
  void dispose() {
    _title.dispose();
    _description.dispose();
    _examYear.dispose();
    super.dispose();
  }

  bool get _needsExam => _type == ResourceType.examen || _type == ResourceType.corrige;

  Future<void> _guardPick(Future<void> Function() pick) async {
    try {
      await pick();
    } catch (_) {
      if (mounted) showToast(context, 'Impossible d\'ouvrir les fichiers : autorisez l\'accès dans les réglages du téléphone.');
    }
  }

  Future<void> _addPhotos({bool camera = false}) => _guardPick(() async {
        final room = maxPhotos - _photos.length;
        if (room <= 0) return showToast(context, '$maxPhotos photos au plus.');
        final files = camera ? [?await takePhoto()] : await pickPhotos(limit: room);
        if (!mounted || files.isEmpty) return;
        setState(() {
          _document = null;
          _photos.addAll(files.take(room));
        });
      });

  Future<void> _pickDocument() => _guardPick(() async {
        final f = await pickDocument();
        if (!mounted || f == null) return;
        setState(() {
          _photos.clear();
          _document = f;
        });
        await _send([f]);
      });

  Future<void> _send(List<LocalFile> files) async {
    setState(() {
      _uploadError = null;
      _progress = 0;
    });
    try {
      final json = await uploadFiles(ref.read(dioProvider), '/api/resources/files', files, field: 'files', onProgress: (p) {
        if (mounted) setState(() => _progress = p);
      });
      final uploaded = UploadedFileResponse.fromJson(json);
      if (!mounted) return;
      setState(() => _uploaded = uploaded);
      // Titre proposé : le nom du document, sans extension (modifiable).
      if (_title.text.isEmpty && _document != null) _title.text = _document!.name.replaceAll(RegExp(r'\.\w+$'), '').replaceAll(RegExp(r'[_-]+'), ' ');
    } catch (e) {
      if (mounted) setState(() => _uploadError = e);
    } finally {
      if (mounted) setState(() => _progress = null);
    }
  }

  void _restart() => setState(() {
        _uploaded = null;
        _document = null;
        _photos.clear();
        _uploadError = null;
      });

  String? get _reason {
    final editing = widget.editId != null;
    if (!editing && _uploaded == null) return 'Commencez par envoyer le fichier.';
    if (_subject == null) return 'Choisissez la matière.';
    if (_title.text.trim().length < 3) return 'Donnez un titre (3 caractères au moins).';
    if (_needsExam && int.tryParse(_examYear.text.trim()) == null) return 'Indiquez l\'année de l\'examen.';
    if (!editing && !_rules) return 'Confirmez que votre document respecte les règles.';
    return null;
  }

  Future<void> _save(ResourceCatalogResponse catalog) async {
    setState(() => _tried = true);
    if (_reason != null) return showToast(context, _reason!);
    setState(() {
      _busy = true;
      _saveError = null;
    });
    try {
      if (widget.editId case final id?) {
        await guard(ref.read(apiProvider).resources.updateResource(
              id: id,
              body: UpdateResourceRequest(
                subjectKey: _subject!,
                type: _type,
                examYear: _needsExam ? int.tryParse(_examYear.text.trim()) : null,
                examSession: _needsExam ? _session : null,
                title: _title.text.trim(),
                description: _description.text.trim().isEmpty ? null : _description.text.trim(),
                anonymous: _anonymous,
              ),
            ));
        if (!mounted) return;
        showToast(context, 'Ressource modifiée.');
        context.pop();
        return;
      }
      final detail = await guard(ref.read(apiProvider).resources.createResource(
            body: CreateResourceRequest(
              fileId: _uploaded!.fileId,
              program: catalog.program,
              level: catalog.level,
              subjectKey: _subject!,
              type: _type,
              examYear: _needsExam ? int.tryParse(_examYear.text.trim()) : null,
              examSession: _needsExam ? _session : null,
              title: _title.text.trim(),
              description: _description.text.trim().isEmpty ? null : _description.text.trim(),
              anonymous: _anonymous,
              acceptRules: _rules,
            ),
          ));
      if (!mounted) return;
      showToast(context, 'Ressource publiée.');
      context.pushReplacement('/ressources/${detail.resource.id}');
    } catch (e) {
      if (mounted) setState(() => _saveError = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  /// Modification : les champs reprennent la ressource existante (une seule fois).
  void _prefill(ResourceDetail d) {
    if (_prefilled) return;
    _prefilled = true;
    final r = d.resource;
    _subject = r.subjectKey;
    _type = r.type;
    _title.text = r.title;
    _description.text = d.description ?? '';
    _examYear.text = r.examYear?.toString() ?? '';
    _session = r.examSession ?? ExamSession.principale;
    _anonymous = d.anonymous;
  }

  @override
  Widget build(BuildContext context) {
    if (widget.editId case final id?) {
      final existing = ref.watch(_editProvider(id));
      return Scaffold(
        appBar: AppBar(title: const Text('Modifier la ressource')),
        body: AsyncView(
          value: existing,
          onRetry: () => ref.invalidate(_editProvider(id)),
          builder: (d) {
            _prefill(d);
            final catalog = ref.watch(_catalogProvider((program: d.resource.program, level: d.resource.level)));
            return AsyncView(
              value: catalog,
              onRetry: () => ref.invalidate(_catalogProvider),
              builder: (c) => ListView(
                padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7),
                children: [_Step(1, 'Les informations', '${c.program} · ${levelLabel(c.level)} · le fichier ne change pas.'), _infoStep(context, c)],
              ),
            );
          },
        ),
      );
    }
    final catalog = ref.watch(_catalogProvider((program: widget.program, level: widget.level)));
    final quota = ref.watch(_quotaProvider).value;
    return Scaffold(
      appBar: AppBar(title: const Text('Déposer une ressource')),
      body: AsyncView(
        value: catalog,
        onRetry: () => ref.invalidate(_catalogProvider),
        builder: (c) => !c.canDeposit
            ? const EmptyState(
                icon: Icons.lock_outline,
                title: 'Dépôt indisponible',
                text: 'Vérifiez votre adresse universitaire pour déposer des ressources.',
              )
            : ListView(
                padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7),
                children: [
                  if (quota != null) Text('${quota.used} / ${quota.limit} dépôts aujourd\'hui.', style: Theme.of(context).textTheme.bodySmall),
                  _Step(1, 'Le fichier', 'PDF, photo, Word ou PowerPoint, 20 Mo au plus. Jusqu\'à $maxPhotos photos assemblées en un seul PDF, dans l\'ordre.'),
                  _fileStep(context),
                  const SizedBox(height: Space.s5),
                  _Step(2, 'Les informations', '${c.program} · ${levelLabel(c.level)}'),
                  _infoStep(context, c),
                ],
              ),
      ),
    );
  }

  Widget _fileStep(BuildContext context) {
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    if (_uploaded case final u?) {
      final kind = u.kind.json as String? ?? '';
      return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: CircleAvatar(backgroundColor: t.mintSoft, child: Icon(Icons.check, color: t.mintInk)),
          title: Text(_document?.name ?? '${_photos.length} photo${_photos.length > 1 ? 's' : ''} assemblée${_photos.length > 1 ? 's' : ''}'),
          subtitle: Text([kind.toUpperCase(), formatBytes(u.sizeBytes), if (u.pageCount != null) '${u.pageCount} p.'].join(' · ')),
          trailing: TextButton(onPressed: _restart, child: const Text('Changer')),
        ),
        if (u.existingResources.isNotEmpty) ...[
          Text('Ce fichier est déjà publié. Regardez si la ressource existante vous convient ; vous pouvez quand même le publier dans une autre matière.',
              style: text.bodySmall),
          for (final r in u.existingResources) ResourceRow(r),
        ],
      ]);
    }
    if (_progress != null) {
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: Space.s4),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          LinearProgressIndicator(value: _progress! < 1 ? _progress : null),
          const SizedBox(height: Space.s2),
          Text(_progress! < 1 ? 'Envoi… ${(_progress! * 100).round()} %' : 'Vérification du fichier…', style: text.bodySmall),
        ]),
      );
    }
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (_uploadError != null) ...[ErrorBox(_uploadError), const SizedBox(height: Space.s3)],
      Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
        OutlinedButton.icon(onPressed: _pickDocument, icon: const Icon(Icons.description_outlined, size: 18), label: const Text('Choisir un fichier')),
        OutlinedButton.icon(onPressed: () => _addPhotos(camera: true), icon: const Icon(Icons.photo_camera_outlined, size: 18), label: const Text('Prendre des photos')),
        OutlinedButton.icon(onPressed: () => _addPhotos(), icon: const Icon(Icons.photo_library_outlined, size: 18), label: const Text('Galerie')),
      ]),
      if (_photos.isNotEmpty) ...[
        const SizedBox(height: Space.s3),
        for (var i = 0; i < _photos.length; i++)
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: ClipRRect(borderRadius: BorderRadius.circular(Radii.sm), child: Image.file(File(_photos[i].path), width: 48, height: 48, fit: BoxFit.cover)),
            title: Text('Page ${i + 1}'),
            trailing: Row(mainAxisSize: MainAxisSize.min, children: [
              IconButton(tooltip: 'Monter', icon: const Icon(Icons.arrow_upward), onPressed: i == 0 ? null : () => setState(() => _photos.insert(i - 1, _photos.removeAt(i)))),
              IconButton(
                  tooltip: 'Descendre',
                  icon: const Icon(Icons.arrow_downward),
                  onPressed: i == _photos.length - 1 ? null : () => setState(() => _photos.insert(i + 1, _photos.removeAt(i)))),
              IconButton(tooltip: 'Retirer', icon: const Icon(Icons.close), onPressed: () => setState(() => _photos.removeAt(i))),
            ]),
          ),
        FilledButton(
          onPressed: () => _send(List.of(_photos)),
          child: Text(_photos.length == 1 ? 'Envoyer la photo' : 'Assembler et envoyer les ${_photos.length} photos'),
        ),
      ],
    ]);
  }

  Widget _infoStep(BuildContext context, ResourceCatalogResponse c) {
    final text = Theme.of(context).textTheme;
    final subjects = [...c.subjects]..sort((a, b) => a.inTimetable != b.inTimetable ? (a.inTimetable ? -1 : 1) : a.name.compareTo(b.name));
    // Matière reçue en paramètre mais absente du catalogue : on ne la garde pas.
    final subject = subjects.any((s) => s.key == _subject) ? _subject : null;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      AppSelect<String>(
        label: 'Matière',
        value: subject,
        items: [for (final s in subjects) (s.key, s.name)],
        onChanged: (v) => setState(() => _subject = v),
      ),
      if (_tried && subject == null) Padding(padding: const EdgeInsets.only(top: Space.s1), child: Text('Choisissez la matière.', style: TextStyle(color: context.tokens.danger))),
      const SizedBox(height: Space.s4),
      Text('Type', style: text.labelLarge),
      const SizedBox(height: Space.s2),
      Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
        for (final e in typeLabels.entries) ChoiceChip(label: Text(e.value), selected: _type == e.key, onSelected: (_) => setState(() => _type = e.key)),
      ]),
      if (_needsExam) ...[
        const SizedBox(height: Space.s4),
        Row(children: [
          Expanded(
            child: AppTextField(
              label: 'Année',
              controller: _examYear,
              keyboardType: TextInputType.number,
              error: _tried && int.tryParse(_examYear.text.trim()) == null ? 'Indiquez l\'année.' : null,
            ),
          ),
          const SizedBox(width: Space.s3),
          Expanded(
            child: AppSelect<ExamSession>(
              label: 'Session',
              value: _session,
              items: const [(ExamSession.principale, 'Principale'), (ExamSession.rattrapage, 'Rattrapage')],
              onChanged: (v) => setState(() => _session = v ?? ExamSession.principale),
            ),
          ),
        ]),
      ],
      const SizedBox(height: Space.s4),
      AppTextField(
        label: 'Titre',
        controller: _title,
        textCapitalization: TextCapitalization.sentences,
        error: _tried && _title.text.trim().length < 3 ? 'Donnez un titre (3 caractères au moins).' : null,
        onChanged: (_) {
          if (_tried) setState(() {});
        },
      ),
      const SizedBox(height: Space.s3),
      TextField(
        controller: _description,
        minLines: 2,
        maxLines: 5,
        maxLength: 2000,
        textCapitalization: TextCapitalization.sentences,
        decoration: const InputDecoration(labelText: 'Description (facultatif)'),
      ),
      SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: const Text('Publier anonymement'),
        subtitle: const Text('Votre nom n\'apparaît pas ; les modérateurs voient quand même le déposant.'),
        value: _anonymous,
        onChanged: (v) => setState(() => _anonymous = v),
      ),
      const SizedBox(height: Space.s3),
      if (widget.editId == null) ...[
      Text('Règles de dépôt', style: text.titleMedium),
      const SizedBox(height: Space.s1),
      Text('• Pas de livres ni de documents protégés par le droit d\'auteur.\n'
          '• Pas de sujets d\'examen qui n\'ont pas encore eu lieu.\n'
          '• Des documents lisibles, dans la bonne matière.'),
      CheckboxListTile(
        contentPadding: EdgeInsets.zero,
        controlAffinity: ListTileControlAffinity.leading,
        title: const Text('J\'ai lu les règles et mon document les respecte.'),
        value: _rules,
        onChanged: (v) => setState(() => _rules = v ?? false),
      ),
      ],
      if (_saveError != null) ...[
        ErrorBox(_saveError is ApiError && (_saveError as ApiError).code == 'duplicate_resource'
            ? 'Ce fichier est déjà publié dans cette matière.'
            : _saveError),
        const SizedBox(height: Space.s3),
      ],
      FilledButton(
        onPressed: _busy || _progress != null ? null : () => _save(c),
        child: _busy ? const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2.4)) : Text(widget.editId == null ? 'Publier la ressource' : 'Enregistrer'),
      ),
    ]);
  }
}

class _Step extends StatelessWidget {
  const _Step(this.number, this.title, this.hint);
  final int number;
  final String title, hint;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Padding(
      padding: const EdgeInsets.only(top: Space.s3, bottom: Space.s3),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        CircleAvatar(radius: 14, backgroundColor: t.accent, child: Text('$number', style: TextStyle(color: t.onAccent, fontWeight: FontWeight.w700, fontSize: 14))),
        const SizedBox(width: Space.s3),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: Theme.of(context).textTheme.titleMedium),
            Text(hint, style: Theme.of(context).textTheme.bodySmall),
          ]),
        ),
      ]),
    );
  }
}
