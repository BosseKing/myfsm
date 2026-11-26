import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/upload.dart';
import '../../core/widgets/media_image.dart';
import '../../core/widgets/report_sheet.dart';
import '../home/feed_controller.dart' show feedProvider;
import '../resources/resources_pages.dart' show typeLabels;
import '../comments/comments_section.dart';
import '../home/feed_cards.dart';
import '../shell/app_bar.dart';
import '../shell/attachments.dart';

// ---------------------------------------------------------------- J'aime / Commenter

/// Barre d'actions d'une publication du réseau : « J'aime » (mis à jour tout de suite, annulé si le serveur
/// refuse) et « Commenter ».
class NetworkActions extends ConsumerStatefulWidget {
  const NetworkActions({super.key, required this.post, this.onComment});
  final NetworkPost post;
  final VoidCallback? onComment;

  @override
  ConsumerState<NetworkActions> createState() => _NetworkActionsState();
}

class _NetworkActionsState extends ConsumerState<NetworkActions> {
  late bool _liked = widget.post.likedByMe;
  late int _count = widget.post.likeCount;
  bool _busy = false;

  Future<void> _toggle() async {
    if (_busy) return;
    final before = (_liked, _count);
    setState(() {
      _busy = true;
      _liked = !_liked;
      _count += _liked ? 1 : -1;
    });
    try {
      final api = ref.read(apiProvider).network;
      final s = await guard(_liked ? api.likeNetworkPost(id: widget.post.id) : api.unlikeNetworkPost(id: widget.post.id));
      if (!mounted) return;
      setState(() {
        _liked = s.likedByMe;
        _count = s.likeCount;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _liked = before.$1;
        _count = before.$2;
      });
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final color = _liked ? t.accent : t.textSecondary;
    return Container(
      decoration: BoxDecoration(border: Border(top: BorderSide(color: t.border))),
      child: Row(children: [
        Expanded(
          child: TextButton.icon(
            onPressed: _toggle,
            icon: Icon(_liked ? Icons.thumb_up : Icons.thumb_up_outlined, size: 18, color: color),
            label: Text(_count > 0 ? "J'aime · $_count" : "J'aime", style: TextStyle(color: color)),
          ),
        ),
        Expanded(
          child: TextButton.icon(
            onPressed: widget.onComment,
            icon: Icon(Icons.chat_bubble_outline, size: 18, color: t.textSecondary),
            label: Text(widget.post.commentCount > 0 ? 'Commenter · ${widget.post.commentCount}' : 'Commenter', style: TextStyle(color: t.textSecondary)),
          ),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- Une publication

final _networkPostProvider = FutureProvider.autoDispose.family<NetworkPost, String>((ref, id) => guard(ref.read(apiProvider).network.getNetworkPost(id: id)));

/// Une publication du réseau en entier, puis ses commentaires.
class NetworkPostPage extends ConsumerWidget {
  const NetworkPostPage({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final post = ref.watch(_networkPostProvider(id));
    return Scaffold(
      appBar: AppBar(title: const Text('Publication')),
      body: AsyncView(
        value: post,
        onRetry: () => ref.invalidate(_networkPostProvider(id)),
        builder: (p) => ListView(
          padding: const EdgeInsets.only(bottom: Space.s7),
          children: [
            NetworkPostCard(p, full: true),
            const SizedBox(height: Space.s2),
            CommentsSection(
              module: 'Network',
              type: 'Publication',
              id: p.id,
              closedText: p.commentsEnabled ? "Cette publication n'accepte pas de commentaires pour l'instant." : "L'auteur a désactivé les commentaires.",
            ),
          ],
        ),
      ),
    );
  }
}

/// Après une action sur une publication : fil, page de la publication et profils à jour.
void refreshNetworkPost(WidgetRef ref, String id) {
  ref.invalidate(feedProvider);
  ref.invalidate(_networkPostProvider(id));
  ref.invalidate(_profilePostsProvider);
}

/// Menu « ⋯ » d'une publication du réseau (comme le site) : modifier, commentaires, supprimer (les miennes) ;
/// signaler, bloquer l'auteur (celles des autres).
class NetworkPostMenu extends ConsumerWidget {
  const NetworkPostMenu({super.key, required this.post});
  final NetworkPost post;

  Future<void> _run(BuildContext context, WidgetRef ref, String action) async {
    final p = post;
    final api = ref.read(apiProvider);
    try {
      switch (action) {
        case 'edit':
          await context.push('/publier/reseau?modifier=${p.id}');
        case 'comments':
          await guard(api.network.setNetworkPostComments(id: p.id, body: NetworkCommentsEnabledRequest(enabled: !p.commentsEnabled)));
          if (context.mounted) showToast(context, p.commentsEnabled ? 'Commentaires désactivés.' : 'Commentaires activés.');
        case 'report':
          await showReportSheet(
            context,
            title: 'Signaler cette publication',
            send: (reason, comment) => guard(api.interactions.reportInteractionContent(
                body: InteractionContentReport(content: ContentRef(module: 'Network', type: 'Publication', id: p.id), reason: reason, comment: comment))),
          );
        case 'block':
          if (!await confirmAction(context, 'Bloquer ${p.author.name} ?',
              text: 'Vous ne verrez plus vos profils, publications et commentaires respectifs.', action: 'Bloquer', danger: true)) {
            return;
          }
          await guard(api.connections.blockUser(userId: p.author.userId));
          if (context.mounted) showToast(context, '${p.author.name} est bloqué(e).');
        case 'delete':
          if (!await confirmAction(context, 'Supprimer cette publication ?', action: 'Supprimer', danger: true)) return;
          await guard(api.network.deleteNetworkPost(id: p.id));
          if (!context.mounted) return;
          showToast(context, 'Publication supprimée.');
          if (GoRouterState.of(context).uri.path == '/reseau/publications/${p.id}') context.pop();
      }
      refreshNetworkPost(ref, p.id);
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final p = post;
    final items = {
      if (p.isMine) 'edit': 'Modifier',
      if (p.isMine) 'comments': p.commentsEnabled ? 'Désactiver les commentaires' : 'Activer les commentaires',
      if (!p.isMine && !p.reportedByMe) 'report': 'Signaler',
      if (!p.isMine && p.author.handle != null) 'block': 'Bloquer ${p.author.name}',
      if (p.isMine) 'delete': 'Supprimer',
    };
    if (items.isEmpty) return const SizedBox.shrink();
    return PopupMenuButton<String>(
      tooltip: "Plus d'actions",
      icon: Icon(Icons.more_horiz, color: context.tokens.textSecondary),
      onSelected: (a) => _run(context, ref, a),
      itemBuilder: (_) => [
        for (final e in items.entries)
          PopupMenuItem(value: e.key, child: Text(e.value, style: e.key == 'delete' || e.key == 'block' ? TextStyle(color: context.tokens.danger) : null)),
      ],
    );
  }
}

// ---------------------------------------------------------------- Onglet Réseau

final _requestsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).connections.listConnectionRequests(direction: RequestDirection.recues)));
final _suggestionsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).connections.connectionSuggestions()));
final _connectionsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).connections.listConnections()));

/// Réseau : invitations reçues (accepter / ignorer), mes connexions, puis les personnes à connaître.
class NetworkPage extends ConsumerWidget {
  const NetworkPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final requests = ref.watch(_requestsProvider);
    final suggestions = ref.watch(_suggestionsProvider);
    final connections = ref.watch(_connectionsProvider);
    Future<void> refresh() async {
      ref.invalidate(_requestsProvider);
      ref.invalidate(_suggestionsProvider);
      ref.invalidate(_connectionsProvider);
    }

    Future<void> act(Future<void> Function() call, String done) async {
      try {
        await call();
        if (context.mounted) showToast(context, done);
        await refresh();
      } catch (e) {
        if (context.mounted) showToast(context, e.toString());
      }
    }

    final api = ref.read(apiProvider).connections;
    final pending = (requests.value ?? const <RequestDto>[]).where((r) => r.status == RequestStatus.enAttente).toList();
    return Scaffold(
      appBar: const MainAppBar(title: 'Réseau'),
      body: RefreshIndicator(
        onRefresh: refresh,
        child: ListView(
          padding: const EdgeInsets.only(bottom: Space.s7),
          children: [
            if (pending.isNotEmpty) ...[
              _Title('Invitations · ${pending.length}'),
              for (final r in pending)
                _PersonRow(
                  person: r.person,
                  subtitle: r.message,
                  actions: [
                    FilledButton(onPressed: () => act(() => guard(api.acceptConnectionRequest(id: r.id)), 'Vous êtes maintenant connectés.'), child: const Text('Accepter')),
                    OutlinedButton(onPressed: () => act(() => guard(api.ignoreConnectionRequest(id: r.id)), 'Invitation ignorée.'), child: const Text('Ignorer')),
                  ],
                ),
            ],
            _Title('Mes connexions${connections.value != null ? ' · ${connections.value!.length}' : ''}'),
            ...connections.when(
              loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 56))],
              error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
              data: (list) => list.isEmpty
                  ? [const EmptyState(icon: Icons.group_outlined, title: 'Pas encore de connexion', text: 'Connectez-vous avec les étudiants de votre classe.')]
                  : [for (final c in list) _PersonRow(person: c.person)],
            ),
            // Les suggestions viennent après, une fois mes connexions affichées.
            if (connections.hasValue) ...[
              const _Title('Personnes que vous pourriez connaître'),
              ...suggestions.when(
                loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 56))],
                error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                data: (list) => list.isEmpty
                    ? [const EmptyState(icon: Icons.people_outline, title: 'Aucune suggestion pour le moment')]
                    : [
                        for (final s in list)
                          _PersonRow(
                            person: s.person,
                            subtitle: s.mutualCount > 0 ? '${s.mutualCount} connexion${s.mutualCount > 1 ? 's' : ''} en commun' : s.reason,
                            actions: [
                              OutlinedButton.icon(
                                onPressed: () => act(() => guard(api.sendConnectionRequest(body: SendRequest(userId: s.person.userId, message: null))), 'Demande envoyée.'),
                                icon: const Icon(Icons.add, size: 18),
                                label: const Text('Se connecter'),
                              ),
                            ],
                          ),
                      ],
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _Title extends StatelessWidget {
  const _Title(this.text);
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(Space.s4, Space.s5, Space.s4, Space.s2),
        child: Text(text, style: Theme.of(context).textTheme.titleMedium),
      );
}

class _PersonRow extends StatelessWidget {
  const _PersonRow({required this.person, this.subtitle, this.actions = const []});
  final PersonCard person;
  final String? subtitle;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Material(
      color: t.surface,
      child: InkWell(
        onTap: person.handle == null ? null : () => context.push('/membres/${person.handle}'),
        child: Container(
          decoration: BoxDecoration(border: Border(bottom: BorderSide(color: t.border))),
          padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s3),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PersonAvatar(name: person.name, url: person.avatarUrl, size: 48),
            const SizedBox(width: Space.s3),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(person.name, style: Theme.of(context).textTheme.titleMedium),
                if (person.classLabel != null || person.role == 'Enseignant')
                  Text(person.classLabel ?? 'Enseignant', style: Theme.of(context).textTheme.bodySmall),
                if (subtitle != null) Text(subtitle!, style: Theme.of(context).textTheme.bodySmall, maxLines: 2, overflow: TextOverflow.ellipsis),
                if (actions.isNotEmpty) ...[
                  const SizedBox(height: Space.s2),
                  Wrap(spacing: Space.s2, runSpacing: Space.s2, children: actions),
                ],
              ]),
            ),
          ]),
        ),
      ),
    );
  }
}

// ---------------------------------------------------------------- Profil d'un membre

final _profileProvider = FutureProvider.autoDispose.family<ProfileView, String>((ref, handle) => guard(ref.read(apiProvider).profiles.getProfile(handle: handle)));
final _profilePostsProvider = FutureProvider.autoDispose.family<ProfilePostsPage, String>((ref, handle) => guard(ref.read(apiProvider).profiles.getProfilePosts(handle: handle)));
final _myProfileProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).profiles.getMyProfile()));

/// « /profil » : ouvre mon profil (même page que celui des autres).
class MyProfileRedirect extends ConsumerWidget {
  const MyProfileRedirect({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final me = ref.watch(_myProfileProvider);
    return me.when(
      loading: () => const Scaffold(body: Center(child: CircularProgressIndicator())),
      error: (e, _) => Scaffold(appBar: AppBar(), body: Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))),
      data: (p) => MemberPage(handle: p.handle),
    );
  }
}

/// Profil : bannière, photo, nom, classe, présentation, bouton de connexion, publications.
/// Menu « ⋯ » d'un profil (comme le site) : supprimer la connexion, annuler ma demande, signaler le profil,
/// la photo ou la bannière, bloquer.
class _MemberMenu extends ConsumerWidget {
  const _MemberMenu({required this.p, required this.onChanged});
  final ProfileView p;
  final VoidCallback onChanged;

  Future<void> _run(BuildContext context, WidgetRef ref, String action) async {
    final api = ref.read(apiProvider);
    final name = '${p.firstName} ${p.lastName}';
    Future<void> report(String type, String title) => showReportSheet(
          context,
          title: title,
          send: (reason, comment) => guard(api.interactions.reportInteractionContent(
              body: InteractionContentReport(content: ContentRef(module: 'Network', type: type, id: p.userId), reason: reason, comment: comment))),
        );
    try {
      switch (action) {
        case 'remove':
          if (!await confirmAction(context, 'Supprimer la connexion avec $name ?',
              text: 'Vous ne verrez plus vos publications réservées aux connexions.', action: 'Supprimer', danger: true)) {
            return;
          }
          await guard(api.connections.removeConnection(userId: p.userId));
        case 'withdraw':
          if (p.requestId case final id?) await guard(api.connections.withdrawConnectionRequest(id: id));
        case 'profile':
          await report('Profil', 'Signaler le profil');
        case 'photo':
          await report('Photo', 'Signaler la photo');
        case 'banner':
          await report('Banniere', 'Signaler la bannière');
        case 'block':
          if (!await confirmAction(context, 'Bloquer ${p.firstName} ?',
              text: 'Vous ne verrez plus vos profils, publications et commentaires respectifs, et aucune demande de connexion ne sera possible.',
              action: 'Bloquer', danger: true)) {
            return;
          }
          await guard(api.connections.blockUser(userId: p.userId));
          ref.invalidate(feedProvider);
          if (!context.mounted) return;
          showToast(context, '$name est bloqué(e).');
          context.pop();
          return;
      }
      onChanged();
    } catch (e) {
      if (context.mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final items = {
      if (p.relation == Relation.connecte) 'remove': 'Supprimer la connexion',
      if (p.relation == Relation.demandeEnvoyee && p.requestId != null) 'withdraw': 'Annuler ma demande',
      if (!p.reportedByMe) 'profile': 'Signaler le profil',
      if (p.avatarUrl != null) 'photo': 'Signaler la photo',
      if (p.bannerUrl != null) 'banner': 'Signaler la bannière',
      'block': 'Bloquer ${p.firstName}',
    };
    return PopupMenuButton<String>(
      tooltip: "Plus d'actions",
      onSelected: (a) => _run(context, ref, a),
      itemBuilder: (_) => [
        for (final e in items.entries)
          PopupMenuItem(value: e.key, child: Text(e.value, style: e.key == 'block' || e.key == 'remove' ? TextStyle(color: context.tokens.danger) : null)),
      ],
    );
  }
}

class MemberPage extends ConsumerWidget {
  const MemberPage({super.key, required this.handle});
  final String handle;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final profile = ref.watch(_profileProvider(handle));
    final posts = ref.watch(_profilePostsProvider(handle));
    return Scaffold(
      appBar: AppBar(
        title: Text(profile.value != null ? '${profile.value!.firstName} ${profile.value!.lastName}' : 'Profil'),
        actions: [if (profile.value case final p? when p.relation != Relation.moi) _MemberMenu(p: p, onChanged: () => ref.invalidate(_profileProvider(handle)))],
      ),
      body: AsyncView(
        value: profile,
        onRetry: () => ref.invalidate(_profileProvider(handle)),
        builder: (p) => RefreshIndicator(
          onRefresh: () async {
            ref.invalidate(_profileProvider(handle));
            ref.invalidate(_profilePostsProvider(handle));
          },
          child: ListView(
            padding: const EdgeInsets.only(bottom: Space.s7),
            children: [
              _ProfileHeader(p: p, onChanged: () => ref.invalidate(_profileProvider(handle))),
              const SizedBox(height: Space.s2),
              ...posts.when(
                loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 120, radius: 0))],
                error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                data: (page) => page.items.isEmpty
                    ? [const EmptyState(icon: Icons.article_outlined, title: 'Aucune publication')]
                    : [for (final post in page.items) Padding(padding: const EdgeInsets.only(bottom: Space.s2), child: NetworkPostCard(post))],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _ProfileHeader extends ConsumerWidget {
  const _ProfileHeader({required this.p, required this.onChanged});
  final ProfileView p;
  final VoidCallback onChanged;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = context.tokens;
    final name = '${p.firstName} ${p.lastName}';
    final banner = mediaUrl(p.bannerSmallUrl ?? p.bannerUrl);
    final api = ref.read(apiProvider).connections;
    Future<void> act(Future<void> Function() call, String done) async {
      try {
        await call();
        if (context.mounted) showToast(context, done);
        onChanged();
      } catch (e) {
        if (context.mounted) showToast(context, e.toString());
      }
    }

    final Widget? action = switch (p.relation) {
      Relation.moi => OutlinedButton.icon(
          onPressed: () async {
            await context.push('/profil/modifier');
            onChanged();
          },
          icon: const Icon(Icons.edit_outlined, size: 18),
          label: const Text('Modifier mon profil'),
        ),
      Relation.connecte => OutlinedButton.icon(onPressed: null, icon: const Icon(Icons.check, size: 18), label: const Text('Connecté')),
      Relation.demandeEnvoyee => const OutlinedButton(onPressed: null, child: Text('Demande envoyée')),
      Relation.demandeRecue when p.requestId != null => FilledButton(
          onPressed: () => act(() => guard(api.acceptConnectionRequest(id: p.requestId!)), 'Vous êtes maintenant connectés.'),
          child: const Text("Accepter l'invitation"),
        ),
      _ when p.canRequest => FilledButton.icon(
          onPressed: () => act(() => guard(api.sendConnectionRequest(body: SendRequest(userId: p.userId, message: null))), 'Demande envoyée.'),
          icon: const Icon(Icons.person_add_alt, size: 18),
          label: const Text('Se connecter'),
        ),
      _ => null,
    };
    return Container(
      color: t.surface,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        // Bannière moins haute, collée sous l'en-tête (comme le site).
        Stack(clipBehavior: Clip.none, children: [
          AspectRatio(
            aspectRatio: 9 / 2,
            child: banner != null ? MediaImage(banner) : Container(color: t.accentSoft),
          ),
          Positioned(
            left: Space.s4,
            bottom: -44,
            child: Container(
              decoration: BoxDecoration(shape: BoxShape.circle, border: Border.all(color: t.surface, width: 4)),
              child: PersonAvatar(name: name, url: p.avatarSmallUrl ?? p.avatarUrl, size: 92),
            ),
          ),
        ]),
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.s4, 52, Space.s4, Space.s4),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(name, style: Theme.of(context).textTheme.headlineSmall),
            if (p.classLabel != null) Text(p.classLabel!, style: TextStyle(color: t.textSecondary, fontWeight: FontWeight.w500)),
            if (p.bio != null && p.bio!.isNotEmpty) ...[const SizedBox(height: Space.s2), Text(p.bio!)],
            if (p.connectionCount != null) ...[
              const SizedBox(height: Space.s2),
              Text('${p.connectionCount} connexion${p.connectionCount! > 1 ? 's' : ''}', style: TextStyle(color: t.accent, fontWeight: FontWeight.w600)),
            ],
            if (p.tags.isNotEmpty) ...[
              const SizedBox(height: Space.s3),
              Wrap(spacing: Space.s1, runSpacing: Space.s1, children: [
                for (final tag in p.tags)
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: Space.s3, vertical: 4),
                    decoration: BoxDecoration(color: t.bgSubtle, borderRadius: BorderRadius.circular(Radii.pill)),
                    child: Text(tag, style: TextStyle(fontSize: FontSizes.sm, color: t.textSecondary, fontWeight: FontWeight.w600)),
                  ),
              ]),
            ],
            if (action != null) ...[const SizedBox(height: Space.s4), action],
          ]),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- Écrire une publication

/// Publication sur le réseau : texte (gras et listes comme sur le site : **gras**, « - »), visibilité,
/// photos, lien vidéo, ressources jointes.
class NetworkComposerPage extends ConsumerStatefulWidget {
  const NetworkComposerPage({super.key, this.editId});

  /// Modifier une de mes publications (texte, visibilité, pièces jointes).
  final String? editId;

  @override
  ConsumerState<NetworkComposerPage> createState() => _NetworkComposerPageState();
}

class _NetworkComposerPageState extends ConsumerState<NetworkComposerPage> {
  final _text = TextEditingController();
  final _attachments = Attachments();
  NetworkVisibility _visibility = NetworkVisibility.fsm;
  bool _busy = false, _prefilled = false;

  /// Modification : reprend la publication existante (une seule fois).
  void _prefill(NetworkPost p) {
    if (_prefilled) return;
    _prefilled = true;
    _text.text = p.body;
    _visibility = p.visibility;
    final a = _attachments;
    a.images.addAll([for (final i in p.images) (id: i.id, path: null, url: i.url)]);
    a.resources.addAll([
      for (final r in p.resources) (id: r.id, title: r.title, subtitle: '${typeLabels[ResourceType.fromJson(r.type)] ?? r.type} · ${r.subjectName}'),
    ]);
    if (p.video case final v?) {
      a.video.text = v.source == 'YouTube' ? 'https://youtu.be/${v.ref}' : v.ref;
      a.showVideo = true;
    }
  }

  @override
  void dispose() {
    _text.dispose();
    _attachments.dispose();
    super.dispose();
  }

  static Future<String> _uploadImage(WidgetRef ref, LocalFile file) async =>
      UploadedImage.fromJson(await uploadFiles(ref.read(dioProvider), '/api/network/posts/images', [file])).id;

  Future<void> _publish() async {
    final a = _attachments;
    if (_text.text.trim().isEmpty && a.isEmpty) return showToast(context, 'Écrivez un texte ou ajoutez une photo.');
    if (a.busy) return showToast(context, 'Patientez : les photos sont en cours d\'envoi.');
    setState(() => _busy = true);
    try {
      final body = NetworkPostRequest(body: _text.text.trim(), visibility: _visibility, imageIds: a.imageIds, videoUrl: a.videoUrl, resourceIds: a.resourceIds);
      final api = ref.read(apiProvider).network;
      if (widget.editId case final id?) {
        await guard(api.updateNetworkPost(id: id, body: body));
        refreshNetworkPost(ref, id);
        if (!mounted) return;
        showToast(context, 'Publication modifiée.');
        context.pop();
        return;
      }
      final post = await guard(api.createNetworkPost(body: body));
      if (!mounted) return;
      showToast(context, 'Publication en ligne.');
      context.pushReplacement('/reseau/publications/${post.id}');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(currentUserProvider);
    if (widget.editId case final id?) {
      final existing = ref.watch(_networkPostProvider(id));
      if (existing.value case final p?) {
        _prefill(p);
      } else {
        return Scaffold(
          appBar: AppBar(title: const Text('Modifier la publication')),
          body: AsyncView(value: existing, onRetry: () => ref.invalidate(_networkPostProvider(id)), builder: (_) => const SizedBox.shrink()),
        );
      }
    }
    return Scaffold(
      appBar: AppBar(
        title: Text(widget.editId == null ? 'Créer une publication' : 'Modifier la publication'),
        actions: [
          Padding(
            padding: const EdgeInsets.only(right: Space.s3),
            child: FilledButton(onPressed: _busy ? null : _publish, style: FilledButton.styleFrom(minimumSize: const Size(0, 38)), child: const Text('Publier')),
          ),
        ],
      ),
      body: ListView(
        padding: const EdgeInsets.all(Space.s4),
        children: [
          Row(children: [
            PersonAvatar(name: user.fullName, size: 44),
            const SizedBox(width: Space.s3),
            Expanded(child: Text(user.fullName, style: Theme.of(context).textTheme.titleMedium)),
          ]),
          const SizedBox(height: Space.s3),
          SegmentedButton<NetworkVisibility>(
            segments: const [
              ButtonSegment(value: NetworkVisibility.connexions, label: Text('Mes connexions'), icon: Icon(Icons.person_outline)),
              ButtonSegment(value: NetworkVisibility.fsm, label: Text('Toute la FSM'), icon: Icon(Icons.groups_outlined)),
            ],
            selected: {_visibility},
            showSelectedIcon: false,
            onSelectionChanged: (s) => setState(() => _visibility = s.first),
          ),
          const SizedBox(height: Space.s4),
          TextField(
            controller: _text,
            autofocus: true,
            minLines: 6,
            maxLines: 14,
            maxLength: 3000,
            textCapitalization: TextCapitalization.sentences,
            decoration: InputDecoration(hintText: 'Quoi de neuf, ${user.firstName} ?'),
          ),
          AttachmentsEditor(attachments: _attachments, upload: _uploadImage),
        ],
      ),
    );
  }
}
