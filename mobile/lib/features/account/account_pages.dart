import 'dart:async';
import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_error.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/upload.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../../core/widgets/media_image.dart';
import '../auth/group_picker.dart';

const verificationLabels = {
  VerificationMethod.universityEmail: 'adresse universitaire',
  VerificationMethod.delegate: 'délégué',
  VerificationMethod.admin: 'administrateur',
  VerificationMethod.invitation: 'invitation',
};

// ---------------------------------------------------------------- Changer de classe

/// Changer de classe (un changement par période de 30 jours) ; obligatoire en début d'année (mustReselectGroup).
class ChangeGroupPage extends ConsumerStatefulWidget {
  const ChangeGroupPage({super.key});

  @override
  ConsumerState<ChangeGroupPage> createState() => _ChangeGroupPageState();
}

class _ChangeGroupPageState extends ConsumerState<ChangeGroupPage> {
  ({String id, String name})? _group;
  bool _busy = false;
  Object? _error;

  Future<void> _save() async {
    if (_group == null) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final auth = await guard(ref.read(apiProvider).me.changeMyGroup(body: ChangeGroupRequest(groupId: _group!.id)));
      ref.read(sessionProvider.notifier).apply(auth);
      if (!mounted) return;
      showToast(context, 'Classe enregistrée : ${auth.user.group?.fullName ?? _group!.name}.');
      context.go('/');
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(currentUserProvider);
    final forced = user.mustReselectGroup;
    final text = Theme.of(context).textTheme;
    final tooSoon = _error is ApiError && (_error as ApiError).code == 'group_change_too_soon';
    return Scaffold(
      appBar: AppBar(title: Text(forced ? 'Choisissez votre classe' : 'Changer de classe'), automaticallyImplyLeading: !forced),
      body: ListView(padding: const EdgeInsets.all(Space.s4), children: [
        if (forced)
          NoticeBox('Nouvelle année universitaire. Indiquez votre classe pour continuer à utiliser myFsm.'
                '${user.group != null ? ' Votre classe précédente était ${user.group!.fullName}.' : ''}', success: false)
        else if (!user.canChangeGroup)
          NoticeBox('Vous avez déjà changé de classe récemment. Prochain changement possible le ${formatDate(user.nextGroupChangeAllowedAt)}.', success: false)
        else
          Text(
            'Classe actuelle : ${user.group?.fullName ?? 'aucune'}. Après les 24 h suivant l\'inscription, un seul changement est possible '
            'par période de 30 jours.${user.role == UserRole.delegue ? ' En tant que délégué, changer de classe vous fera repasser étudiant.' : ''}',
            style: text.bodyMedium,
          ),
        const SizedBox(height: Space.s4),
        if (_error != null) ...[
          ErrorBox(tooSoon ? 'Changement refusé : un seul changement par période de 30 jours.' : _error),
          const SizedBox(height: Space.s3),
        ],
        GroupPicker(onChanged: (g) => setState(() => _group = g)),
        const SizedBox(height: Space.s5),
        FilledButton(
          onPressed: _busy || _group == null || (_group!.id == user.group?.id && !forced) || (!forced && !user.canChangeGroup) ? null : _save,
          child: _busy ? const _Spinner() : Text(forced ? 'Confirmer ma classe' : 'Changer de classe'),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- Mot de passe

/// Changer de mot de passe ; obligatoire avant tout le reste si le compte l'exige (mustChangePassword).
class ChangePasswordPage extends ConsumerStatefulWidget {
  const ChangePasswordPage({super.key});

  @override
  ConsumerState<ChangePasswordPage> createState() => _ChangePasswordPageState();
}

class _ChangePasswordPageState extends ConsumerState<ChangePasswordPage> {
  final _current = TextEditingController(), _next = TextEditingController(), _confirm = TextEditingController();
  bool _tried = false, _busy = false;
  Object? _error;

  @override
  void dispose() {
    _current.dispose();
    _next.dispose();
    _confirm.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() => _tried = true);
    if (_current.text.isEmpty || _next.text.length < 8 || _next.text != _confirm.text) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final auth = await guard(ref.read(apiProvider).auth.changePassword(
            body: ChangePasswordRequest(currentPassword: _current.text, newPassword: _next.text, confirmPassword: _confirm.text),
          ));
      ref.read(sessionProvider.notifier).apply(auth);
      if (!mounted) return;
      showToast(context, 'Mot de passe modifié. Vos autres appareils ont été déconnectés.');
      context.go('/');
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final forced = ref.watch(currentUserProvider).mustChangePassword;
    return Scaffold(
      appBar: AppBar(title: const Text('Changer de mot de passe'), automaticallyImplyLeading: !forced),
      body: AutofillGroup(
        child: ListView(padding: const EdgeInsets.all(Space.s4), children: [
          if (forced) ...[
            const NoticeBox('Pour sécuriser votre compte, choisissez un nouveau mot de passe avant de continuer.', success: false),
            const SizedBox(height: Space.s4),
          ],
          if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
          PasswordField(label: 'Mot de passe actuel', controller: _current, error: _tried && _current.text.isEmpty ? 'Indiquez votre mot de passe actuel.' : null),
          const SizedBox(height: Space.s3),
          PasswordField(
            label: 'Nouveau mot de passe',
            controller: _next,
            newPassword: true,
            hint: '8 caractères minimum, différent de l\'actuel.',
            error: _tried && _next.text.length < 8 ? '8 caractères minimum.' : null,
          ),
          const SizedBox(height: Space.s3),
          PasswordField(
            label: 'Confirmation',
            controller: _confirm,
            newPassword: true,
            error: _tried && _confirm.text != _next.text ? 'Les mots de passe ne correspondent pas.' : null,
            onSubmitted: (_) => _submit(),
          ),
          const SizedBox(height: Space.s5),
          FilledButton(onPressed: _busy ? null : _submit, child: _busy ? const _Spinner() : const Text('Enregistrer')),
          if (forced) ...[
            const SizedBox(height: Space.s3),
            TextButton(onPressed: () => ref.read(sessionProvider.notifier).logout(), child: const Text('Se déconnecter')),
          ],
        ]),
      ),
    );
  }
}

// ---------------------------------------------------------------- Délégué : Ma classe

final _classmatesProvider = FutureProvider.autoDispose.family<List<ClassmateResponse>, bool>(
    (ref, onlyUnverified) => guard(ref.read(apiProvider).delegate.listClassmates(verified: onlyUnverified ? false : null)));

/// Délégué : les étudiants de sa classe ; « Valider » vérifie le compte de ceux qu'il connaît.
class DelegatePage extends ConsumerStatefulWidget {
  const DelegatePage({super.key});

  @override
  ConsumerState<DelegatePage> createState() => _DelegatePageState();
}

class _DelegatePageState extends ConsumerState<DelegatePage> {
  bool _onlyUnverified = true;
  String? _verifying;

  Future<void> _verify(ClassmateResponse s) async {
    setState(() => _verifying = s.id);
    try {
      await guard(ref.read(apiProvider).delegate.verifyClassmate(studentId: s.id));
      ref.invalidate(_classmatesProvider);
      if (mounted) showToast(context, '${s.firstName} ${s.lastName} est vérifié(e).');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _verifying = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(currentUserProvider);
    final list = ref.watch(_classmatesProvider(_onlyUnverified));
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(title: const Text('Ma classe')),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s2),
          child: Text('Étudiants de ${user.group?.fullName ?? 'votre classe'}. Validez ceux que vous connaissez : leur compte sera vérifié.',
              style: Theme.of(context).textTheme.bodySmall),
        ),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.s4),
          child: SegmentedButton<bool>(
            segments: const [ButtonSegment(value: true, label: Text('À valider')), ButtonSegment(value: false, label: Text('Tous'))],
            selected: {_onlyUnverified},
            showSelectedIcon: false,
            onSelectionChanged: (s) => setState(() => _onlyUnverified = s.first),
          ),
        ),
        Expanded(
          child: RefreshIndicator(
            onRefresh: () => ref.refresh(_classmatesProvider(_onlyUnverified).future),
            child: AsyncView(
              value: list,
              onRetry: () => ref.invalidate(_classmatesProvider),
              builder: (items) => items.isEmpty
                  ? ListView(children: [
                      _onlyUnverified
                          ? const EmptyState(icon: Icons.check_circle_outline, title: 'Tout le monde est validé', text: 'Aucun étudiant de votre classe n\'attend de validation.')
                          : const EmptyState(icon: Icons.group_outlined, title: 'Personne d\'autre pour l\'instant', text: 'Aucun autre étudiant n\'est inscrit dans votre classe.'),
                    ])
                  : ListView(padding: const EdgeInsets.only(top: Space.s2, bottom: Space.s7), children: [
                      for (final s in items)
                        Material(
                          color: t.surface,
                          child: ListTile(
                            shape: Border(bottom: BorderSide(color: t.border)),
                            leading: PersonAvatar(name: '${s.firstName} ${s.lastName}', size: 40),
                            title: Text('${s.firstName} ${s.lastName}', style: const TextStyle(fontWeight: FontWeight.w600)),
                            subtitle: Text([
                              if (s.role == UserRole.delegue) 'Délégué',
                              s.isVerified ? 'Vérifié${s.verificationMethod != null ? ' (${verificationLabels[s.verificationMethod]})' : ''}' : 'Non vérifié',
                              'inscrit le ${formatDate(s.createdAt)}',
                            ].join(' · ')),
                            trailing: s.isVerified
                                ? Icon(Icons.verified_outlined, color: t.mintInk)
                                : FilledButton(
                                    onPressed: _verifying != null ? null : () => _verify(s),
                                    style: FilledButton.styleFrom(minimumSize: const Size(0, 36)),
                                    child: _verifying == s.id ? const _Spinner() : const Text('Valider'),
                                  ),
                          ),
                        ),
                    ]),
            ),
          ),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- Modifier mon profil

final myProfileEditProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).profiles.getMyProfile()));

/// Modifier mon profil (comme le site) : photo et bannière recadrées, bio (300), 15 compétences, liens https.
class ProfileEditPage extends ConsumerWidget {
  const ProfileEditPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final profile = ref.watch(myProfileEditProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('Modifier mon profil')),
      body: AsyncView(value: profile, onRetry: () => ref.invalidate(myProfileEditProvider), builder: (p) => _ProfileForm(p)),
    );
  }
}

class _ProfileForm extends ConsumerStatefulWidget {
  const _ProfileForm(this.profile);
  final ProfileView profile;

  @override
  ConsumerState<_ProfileForm> createState() => _ProfileFormState();
}

class _ProfileFormState extends ConsumerState<_ProfileForm> {
  late final _bio = TextEditingController(text: widget.profile.bio ?? '');
  late final _linkedIn = TextEditingController(text: widget.profile.linkedIn ?? '');
  late final _gitHub = TextEditingController(text: widget.profile.gitHub ?? '');
  late final _website = TextEditingController(text: widget.profile.website ?? '');
  final _tag = TextEditingController();
  late final List<String> _tags = [...widget.profile.tags];
  late ProfileView _profile = widget.profile;
  bool _busy = false;
  String? _pictureBusy;
  Object? _error;

  @override
  void dispose() {
    for (final c in [_bio, _linkedIn, _gitHub, _website, _tag]) {
      c.dispose();
    }
    super.dispose();
  }

  void _addTag() {
    final value = _tag.text.trim().replaceAll(RegExp(r'\s+'), ' ');
    _tag.clear();
    if (value.isEmpty || _tags.length >= 15 || _tags.any((x) => x.toLowerCase() == value.toLowerCase())) return;
    setState(() => _tags.add(value.length > 30 ? value.substring(0, 30) : value));
  }

  Future<void> _save() async {
    _addTag();
    setState(() {
      _busy = true;
      _error = null;
    });
    String? link(TextEditingController c) => c.text.trim().isEmpty ? null : c.text.trim();
    try {
      await guard(ref.read(apiProvider).profiles.updateMyProfile(
            body: ProfileRequest(bio: _bio.text.trim(), tags: _tags, linkedIn: link(_linkedIn), gitHub: link(_gitHub), website: link(_website)),
          ));
      ref.invalidate(myProfileEditProvider);
      if (!mounted) return;
      showToast(context, 'Profil enregistré.');
      context.pop();
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  /// Photo (carrée, affichée en rond) ou bannière (3:1) : choisir, recadrer, envoyer.
  Future<void> _changePicture(String kind) async {
    final XFile? picked;
    try {
      picked = await ImagePicker().pickImage(source: ImageSource.gallery, maxWidth: 3000, maxHeight: 3000);
    } catch (_) {
      if (mounted) showToast(context, 'Impossible d\'ouvrir les photos : autorisez l\'accès dans les réglages du téléphone.');
      return;
    }
    if (picked == null || !mounted) return;
    final cropped = await Navigator.of(context).push<File>(MaterialPageRoute(
      fullscreenDialog: true,
      builder: (_) => CropPage(file: File(picked!.path), aspect: kind == 'avatar' ? 1 : 3, round: kind == 'avatar'),
    ));
    if (cropped == null || !mounted) return;
    setState(() => _pictureBusy = kind);
    try {
      final json = await uploadFiles(ref.read(dioProvider), '/api/me/profile/$kind',
          [LocalFile(path: cropped.path, name: kind == 'avatar' ? 'photo.png' : 'banniere.png', size: await cropped.length())]);
      setState(() => _profile = ProfileView.fromJson(json));
      ref.invalidate(myProfileEditProvider);
      if (mounted) showToast(context, kind == 'avatar' ? 'Photo mise à jour.' : 'Bannière mise à jour.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _pictureBusy = null);
      unawaited(cropped.delete().then((_) {}, onError: (_) {}));
    }
  }

  Future<void> _removePicture(String kind) async {
    setState(() => _pictureBusy = kind);
    try {
      final api = ref.read(apiProvider).profiles;
      final p = await guard(kind == 'avatar' ? api.removeMyAvatar() : api.removeMyBanner());
      if (mounted) setState(() => _profile = p);
      ref.invalidate(myProfileEditProvider);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _pictureBusy = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    final p = _profile;
    final banner = p.bannerSmallUrl ?? p.bannerUrl;
    Widget pictureActions(String kind, bool has) => Wrap(spacing: Space.s2, children: [
          OutlinedButton.icon(
            onPressed: _pictureBusy != null ? null : () => _changePicture(kind),
            icon: _pictureBusy == kind ? const _Spinner() : const Icon(Icons.photo_outlined, size: 18),
            label: Text(has ? 'Changer' : 'Ajouter'),
          ),
          if (has) TextButton(onPressed: _pictureBusy != null ? null : () => _removePicture(kind), child: Text('Retirer', style: TextStyle(color: t.danger))),
        ]);
    return ListView(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7), children: [
      Text('Bannière', style: text.titleMedium),
      const SizedBox(height: Space.s2),
      AspectRatio(
        aspectRatio: 3,
        child: ClipRRect(
          borderRadius: BorderRadius.circular(Radii.sm),
          child: banner != null ? MediaImage(banner) : Container(color: t.accentSoft),
        ),
      ),
      pictureActions('banner', banner != null),
      const SizedBox(height: Space.s4),
      Row(children: [
        PersonAvatar(name: '${p.firstName} ${p.lastName}', url: p.avatarSmallUrl ?? p.avatarUrl, size: 72),
        const SizedBox(width: Space.s4),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('Photo', style: text.titleMedium),
            pictureActions('avatar', p.avatarUrl != null),
          ]),
        ),
      ]),
      const SizedBox(height: Space.s5),
      TextField(
        controller: _bio,
        minLines: 3,
        maxLines: 6,
        maxLength: 300,
        textCapitalization: TextCapitalization.sentences,
        decoration: const InputDecoration(labelText: 'Bio', hintText: 'Quelques mots sur vous, vos projets, ce que vous cherchez…'),
      ),
      const SizedBox(height: Space.s2),
      Text('Compétences et centres d\'intérêt · ${_tags.length} / 15', style: text.labelLarge),
      const SizedBox(height: Space.s2),
      Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
        for (final tag in _tags) InputChip(label: Text(tag), onDeleted: () => setState(() => _tags.remove(tag))),
      ]),
      if (_tags.length < 15) ...[
        const SizedBox(height: Space.s2),
        TextField(
          controller: _tag,
          maxLength: 30,
          textInputAction: TextInputAction.done,
          decoration: InputDecoration(
            hintText: 'Python, robotique, photo…',
            suffixIcon: IconButton(tooltip: 'Ajouter', icon: const Icon(Icons.add), onPressed: _addTag),
          ),
          onSubmitted: (_) => _addTag(),
        ),
      ],
      const SizedBox(height: Space.s2),
      AppTextField(label: 'LinkedIn', controller: _linkedIn, keyboardType: TextInputType.url, hint: 'https://www.linkedin.com/in/…'),
      const SizedBox(height: Space.s3),
      AppTextField(label: 'GitHub', controller: _gitHub, keyboardType: TextInputType.url, hint: 'https://github.com/…'),
      const SizedBox(height: Space.s3),
      AppTextField(label: 'Portfolio', controller: _website, keyboardType: TextInputType.url, hint: 'Adresses https uniquement.'),
      const SizedBox(height: Space.s4),
      if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
      FilledButton(onPressed: _busy ? null : _save, child: _busy ? const _Spinner() : const Text('Enregistrer')),
    ]);
  }
}

/// Recadrage (déplacer, zoomer avec deux doigts) au format voulu ; renvoie une image PNG (800 px de haut
/// pour une photo, 1500 × 500 pour une bannière). Le serveur la recompresse et retire les métadonnées.
class CropPage extends StatefulWidget {
  const CropPage({super.key, required this.file, required this.aspect, this.round = false});
  final File file;
  final double aspect;
  final bool round;

  @override
  State<CropPage> createState() => _CropPageState();
}

class _CropPageState extends State<CropPage> {
  final _controller = TransformationController();
  ui.Image? _image;
  Size _box = Size.zero, _child = Size.zero;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final codec = await ui.instantiateImageCodec(await widget.file.readAsBytes());
      final frame = await codec.getNextFrame();
      if (mounted) setState(() => _image = frame.image);
    } catch (_) {
      if (mounted) setState(() => _error = 'Image illisible : choisissez une photo JPG ou PNG.');
    }
  }

  @override
  void dispose() {
    _controller.dispose();
    _image?.dispose();
    super.dispose();
  }

  /// L'image remplit la zone (comme « cover »), centrée au départ.
  void _layout(Size box) {
    final img = _image!;
    if (box == _box) return;
    _box = box;
    final scale = (box.width / img.width) > (box.height / img.height) ? box.width / img.width : box.height / img.height;
    _child = Size(img.width * scale, img.height * scale);
    _controller.value = Matrix4.translationValues(-(_child.width - box.width) / 2, -(_child.height - box.height) / 2, 0);
  }

  Future<void> _done() async {
    final img = _image;
    if (img == null) return;
    setState(() => _busy = true);
    try {
      // Zone visible → coordonnées dans l'image d'origine.
      final m = _controller.value;
      final scale = m.getMaxScaleOnAxis();
      final tx = m.getTranslation().x, ty = m.getTranslation().y;
      final toImage = img.width / _child.width;
      final src = Rect.fromLTWH((-tx / scale) * toImage, (-ty / scale) * toImage, (_box.width / scale) * toImage, (_box.height / scale) * toImage);
      final outW = widget.aspect == 1 ? 800 : 1500, outH = (outW / widget.aspect).round();
      final recorder = ui.PictureRecorder();
      Canvas(recorder).drawImageRect(img, src, Rect.fromLTWH(0, 0, outW.toDouble(), outH.toDouble()), Paint()..filterQuality = FilterQuality.high);
      final out = await recorder.endRecording().toImage(outW, outH);
      final bytes = await out.toByteData(format: ui.ImageByteFormat.png);
      out.dispose();
      final file = File('${Directory.systemTemp.path}/recadrage-${DateTime.now().millisecondsSinceEpoch}.png');
      await file.writeAsBytes(bytes!.buffer.asUint8List());
      if (mounted) Navigator.pop(context, file);
    } catch (_) {
      if (mounted) setState(() => _error = 'Recadrage impossible. Réessayez avec une autre photo.');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final img = _image;
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: Text(widget.round ? 'Recadrer la photo' : 'Recadrer la bannière'),
        actions: [TextButton(onPressed: img == null || _busy ? null : _done, child: const Text('Valider', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)))],
      ),
      body: _error != null
          ? Center(child: Padding(padding: const EdgeInsets.all(Space.s5), child: Text(_error!, style: const TextStyle(color: Colors.white), textAlign: TextAlign.center)))
          : img == null
              ? const Center(child: CircularProgressIndicator())
              : Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                  Padding(
                    padding: const EdgeInsets.all(Space.s4),
                    child: AspectRatio(
                      aspectRatio: widget.aspect,
                      child: LayoutBuilder(builder: (context, c) {
                        _layout(c.biggest);
                        return ClipRRect(
                          borderRadius: BorderRadius.circular(widget.round ? c.maxWidth / 2 : Radii.sm),
                          child: InteractiveViewer(
                            transformationController: _controller,
                            constrained: false,
                            minScale: 1,
                            maxScale: 4,
                            boundaryMargin: EdgeInsets.zero,
                            child: RawImage(image: img, width: _child.width, height: _child.height, fit: BoxFit.fill),
                          ),
                        );
                      }),
                    ),
                  ),
                  Text(
                    widget.round ? 'Déplacez et zoomez avec deux doigts. La photo s\'affiche en rond.' : 'Déplacez et zoomez avec deux doigts. Format large, en haut de votre profil.',
                    style: const TextStyle(color: Colors.white70),
                    textAlign: TextAlign.center,
                  ),
                  if (_busy) const Padding(padding: EdgeInsets.all(Space.s4), child: CircularProgressIndicator()),
                ]),
    );
  }
}

class _Spinner extends StatelessWidget {
  const _Spinner();

  @override
  Widget build(BuildContext context) => const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2));
}
