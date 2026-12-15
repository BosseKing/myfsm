import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/upload.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/media_image.dart';
import '../resources/resources_pages.dart' show typeLabels;

/// Pièces jointes d'une publication en cours d'écriture (comme sur le site) : 10 photos, un lien vidéo,
/// 5 ressources déjà déposées. Les photos partent dès qu'elles sont choisies ; on garde leur identifiant.
class Attachments extends ChangeNotifier {
  static const maxImages = 10, maxResources = 5;

  /// Photo envoyée : chemin local (nouvelle) ou adresse (déjà publiée, en modification).
  final images = <({String id, String? path, String? url})>[];
  final resources = <({String id, String title, String subtitle})>[];
  final video = TextEditingController();
  bool showVideo = false;
  int uploading = 0;

  bool get busy => uploading > 0;
  bool get isEmpty => images.isEmpty && resources.isEmpty && video.text.trim().isEmpty;
  List<String>? get imageIds => images.isEmpty ? null : [for (final i in images) i.id];
  List<String>? get resourceIds => resources.isEmpty ? null : [for (final r in resources) r.id];
  String? get videoUrl => video.text.trim().isEmpty ? null : video.text.trim();

  void changed() => notifyListeners();

  @override
  void dispose() {
    video.dispose();
    super.dispose();
  }
}

/// Envoie une photo et renvoie son identifiant (point d'envoi différent pour le réseau et les communautés).
typedef ImageUploader = Future<String> Function(WidgetRef ref, LocalFile file);

final _myResourcesProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).resources.getMyResources()));

class AttachmentsEditor extends ConsumerStatefulWidget {
  const AttachmentsEditor({super.key, required this.attachments, required this.upload});
  final Attachments attachments;
  final ImageUploader upload;

  @override
  ConsumerState<AttachmentsEditor> createState() => _AttachmentsEditorState();
}

class _AttachmentsEditorState extends ConsumerState<AttachmentsEditor> {
  Attachments get a => widget.attachments;

  Future<void> _addPhotos({bool camera = false}) async {
    final room = Attachments.maxImages - a.images.length - a.uploading;
    if (room <= 0) return showToast(context, '${Attachments.maxImages} photos au plus.');
    List<LocalFile> files;
    try {
      files = camera ? [?await takePhoto()] : await pickPhotos(limit: room);
    } catch (e) {
      if (mounted) showToast(context, 'Impossible d\'ouvrir les photos : autorisez l\'accès dans les réglages du téléphone.');
      return;
    }
    for (final f in files.take(room)) {
      a.uploading++;
      a.changed();
      try {
        final id = await widget.upload(ref, f);
        a.images.add((id: id, path: f.path, url: null));
      } catch (e) {
        if (mounted) showToast(context, e.toString());
      } finally {
        a.uploading--;
        a.changed();
      }
    }
  }

  Future<void> _addResource() async {
    final chosen = await showModalBottomSheet<ResourceListItem>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (_) => _ResourcePicker(exclude: {for (final r in a.resources) r.id}),
    );
    if (chosen == null) return;
    a.resources.add((id: chosen.id, title: chosen.title, subtitle: '${typeLabels[chosen.type] ?? ''} · ${chosen.subjectName}'));
    a.changed();
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return ListenableBuilder(
      listenable: a,
      builder: (context, _) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (a.images.isNotEmpty || a.busy)
          SizedBox(
            height: 92,
            child: ListView(scrollDirection: Axis.horizontal, children: [
              for (final img in a.images)
                Padding(
                  padding: const EdgeInsets.only(right: Space.s2),
                  child: Stack(children: [
                    ClipRRect(
                      borderRadius: BorderRadius.circular(Radii.sm),
                      child: img.path != null ? Image.file(File(img.path!), width: 92, height: 92, fit: BoxFit.cover) : MediaImage(img.url ?? '', width: 92, height: 92),
                    ),
                    Positioned(
                      top: 2,
                      right: 2,
                      child: _RoundButton(
                        icon: Icons.close,
                        label: 'Retirer la photo',
                        onTap: () {
                          a.images.remove(img);
                          a.changed();
                        },
                      ),
                    ),
                  ]),
                ),
              for (var i = 0; i < a.uploading; i++)
                Container(
                  width: 92,
                  height: 92,
                  margin: const EdgeInsets.only(right: Space.s2),
                  decoration: BoxDecoration(color: t.bgSubtle, borderRadius: BorderRadius.circular(Radii.sm)),
                  alignment: Alignment.center,
                  child: const SizedBox.square(dimension: 24, child: CircularProgressIndicator(strokeWidth: 2.4)),
                ),
            ]),
          ),
        if (a.showVideo) ...[
          const SizedBox(height: Space.s3),
          TextField(
            controller: a.video,
            keyboardType: TextInputType.url,
            autocorrect: false,
            decoration: InputDecoration(
              labelText: 'Lien de la vidéo (YouTube ou Facebook)',
              hintText: 'https://youtu.be/…',
              suffixIcon: IconButton(
                tooltip: 'Retirer la vidéo',
                icon: const Icon(Icons.close),
                onPressed: () {
                  a.video.clear();
                  a.showVideo = false;
                  a.changed();
                },
              ),
            ),
          ),
        ],
        for (final r in a.resources)
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: CircleAvatar(backgroundColor: t.mintSoft, child: Icon(Icons.menu_book_outlined, color: t.mintInk, size: 20)),
            title: Text(r.title, maxLines: 1, overflow: TextOverflow.ellipsis),
            subtitle: Text(r.subtitle, maxLines: 1, overflow: TextOverflow.ellipsis),
            trailing: IconButton(
              tooltip: 'Retirer la ressource',
              icon: const Icon(Icons.close),
              onPressed: () {
                a.resources.remove(r);
                a.changed();
              },
            ),
          ),
        const SizedBox(height: Space.s3),
        Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
          OutlinedButton.icon(onPressed: () => _addPhotos(), icon: const Icon(Icons.photo_library_outlined, size: 18), label: const Text('Photos')),
          OutlinedButton.icon(onPressed: () => _addPhotos(camera: true), icon: const Icon(Icons.photo_camera_outlined, size: 18), label: const Text('Appareil photo')),
          if (!a.showVideo)
            OutlinedButton.icon(
              onPressed: () {
                a.showVideo = true;
                a.changed();
              },
              icon: const Icon(Icons.smart_display_outlined, size: 18),
              label: const Text('Vidéo'),
            ),
          if (a.resources.length < Attachments.maxResources)
            OutlinedButton.icon(onPressed: _addResource, icon: const Icon(Icons.menu_book_outlined, size: 18), label: const Text('Ressource')),
        ]),
      ]),
    );
  }
}

class _RoundButton extends StatelessWidget {
  const _RoundButton({required this.icon, required this.label, required this.onTap});
  final IconData icon;
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Semantics(
        button: true,
        label: label,
        child: Material(
          color: Colors.black54,
          shape: const CircleBorder(),
          child: InkWell(customBorder: const CircleBorder(), onTap: onTap, child: Padding(padding: const EdgeInsets.all(4), child: Icon(icon, size: 16, color: Colors.white))),
        ),
      );
}

/// Choisir une de mes ressources visibles (déjà déposées) à joindre.
class _ResourcePicker extends ConsumerWidget {
  const _ResourcePicker({required this.exclude});
  final Set<String> exclude;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final mine = ref.watch(_myResourcesProvider);
    return SafeArea(
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * .7),
        child: mine.when(
          loading: () => const Padding(padding: EdgeInsets.all(Space.s6), child: Center(child: CircularProgressIndicator())),
          error: (e, _) => Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e)),
          data: (list) {
            final items = list.where((r) => r.status == ResourceStatus.visible && !exclude.contains(r.id)).toList();
            return ListView(shrinkWrap: true, children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(Space.s5, 0, Space.s5, Space.s2),
                child: Text('Joindre une de mes ressources', style: Theme.of(context).textTheme.titleLarge),
              ),
              if (items.isEmpty)
                const EmptyState(icon: Icons.menu_book_outlined, title: 'Aucune ressource à joindre', text: 'Déposez d\'abord une ressource depuis l\'onglet Ressources.')
              else
                for (final r in items)
                  ListTile(
                    leading: const Icon(Icons.description_outlined),
                    title: Text(r.title),
                    subtitle: Text('${typeLabels[r.type] ?? ''} · ${r.subjectName}'),
                    onTap: () => Navigator.pop(context, r),
                  ),
              const SizedBox(height: Space.s3),
            ]);
          },
        ),
      ),
    );
  }
}
