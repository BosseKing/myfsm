import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/report_sheet.dart';
import '../comments/comments_section.dart';
import '../home/feed_cards.dart' show CommunityPostCard;
import '../home/feed_controller.dart' show feedProvider;
import 'community_manage.dart';

String communityPath(CommunitySummary c) => '${c.kind == CommunityKind.club ? '/clubs' : '/groupes'}/${c.slug}';

final _clubsProvider = FutureProvider.autoDispose.family<CommunityPage, String>((ref, q) => guard(ref.read(apiProvider).communities.listClubs(q: q.isEmpty ? null : q)));
final _myGroupsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).communities.myGroups()));
final _groupSearchProvider = FutureProvider.autoDispose.family<List<CommunitySummary>, String>(
    (ref, q) => guard(ref.read(apiProvider).communities.searchGroups(q: q.isEmpty ? null : q)));
final _invitationsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).communities.myGroupInvitations()));

/// Clubs de la faculté (recherche, demander un club) ou groupes (invitations, mes groupes, trouver un groupe,
/// créer un groupe), comme le site.
class CommunitiesPage extends ConsumerStatefulWidget {
  const CommunitiesPage({super.key, required this.groups});
  final bool groups;

  @override
  ConsumerState<CommunitiesPage> createState() => _CommunitiesPageState();
}

class _CommunitiesPageState extends ConsumerState<CommunitiesPage> {
  String _q = '';

  void _refresh() {
    ref.invalidate(_clubsProvider);
    ref.invalidate(_myGroupsProvider);
    ref.invalidate(_groupSearchProvider);
    ref.invalidate(_invitationsProvider);
  }

  Future<void> _respond(InvitationDto inv, String action) async {
    final api = ref.read(apiProvider).communities;
    try {
      switch (action) {
        case 'accept':
          await guard(api.acceptGroupInvitation(id: inv.group.id));
        case 'decline':
          await guard(api.declineGroupInvitation(id: inv.group.id));
        default:
          if (!await confirmAction(context, 'Ne plus jamais recevoir d\'invitation de ce groupe ?', action: 'Ignorer', danger: true)) return;
          await guard(api.ignoreGroupInvitations(id: inv.group.id));
      }
      _refresh();
      if (mounted && action == 'accept') showToast(context, 'Vous avez rejoint ${inv.group.name}.');
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(currentUserProvider);
    final verified = !user.isLimited;
    final groups = widget.groups;
    final text = Theme.of(context).textTheme;
    final search = Padding(
      padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s2),
      child: TextField(
        textInputAction: TextInputAction.search,
        decoration: InputDecoration(
          hintText: groups ? 'Nom du groupe' : 'Rechercher un club',
          prefixIcon: const Icon(Icons.search),
          contentPadding: const EdgeInsets.symmetric(vertical: 12),
        ),
        onSubmitted: (v) => setState(() => _q = v.trim()),
      ),
    );
    return Scaffold(
      appBar: AppBar(title: Text(groups ? 'Groupes' : 'Clubs')),
      floatingActionButton: !verified
          ? null
          : FloatingActionButton.extended(
              onPressed: () => context.push(groups ? '/groupes/nouveau' : '/clubs/nouveau').then((_) => _refresh()),
              icon: const Icon(Icons.add),
              label: Text(groups ? 'Créer un groupe' : 'Demander un club'),
            ),
      body: !verified
          ? const EmptyState(icon: Icons.verified_user_outlined, title: 'Vérifiez votre compte', text: 'Les clubs et groupes sont réservés aux comptes vérifiés.')
          : RefreshIndicator(
              onRefresh: () async => _refresh(),
              child: groups
                  ? ListView(padding: const EdgeInsets.only(bottom: 96), children: [
                      ...?ref.watch(_invitationsProvider).value?.let((list) => list.isEmpty
                          ? null
                          : [
                              Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2), child: Text('Invitations', style: text.titleMedium)),
                              for (final inv in list)
                                Card(
                                  margin: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s1),
                                  child: Padding(
                                    padding: const EdgeInsets.all(Space.s3),
                                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                      Row(children: [
                                        PersonAvatar(name: inv.group.name, url: inv.group.imageUrl, size: 40),
                                        const SizedBox(width: Space.s3),
                                        Expanded(
                                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                            Text(inv.group.name, style: const TextStyle(fontWeight: FontWeight.w600)),
                                            Text(
                                                'Invité par ${inv.invitedBy} · ${inv.group.visibility == GroupVisibility.secret ? 'groupe secret' : 'groupe visible'} · ${inv.group.memberCount} membres',
                                                style: text.bodySmall),
                                          ]),
                                        ),
                                      ]),
                                      Wrap(spacing: Space.s2, children: [
                                        FilledButton(onPressed: () => _respond(inv, 'accept'), child: const Text('Accepter')),
                                        OutlinedButton(onPressed: () => _respond(inv, 'decline'), child: const Text('Refuser')),
                                        TextButton(onPressed: () => _respond(inv, 'ignore'), child: const Text('Ignorer ce groupe')),
                                      ]),
                                    ]),
                                  ),
                                ),
                            ]),
                      Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2), child: Text('Mes groupes', style: text.titleMedium)),
                      ...ref.watch(_myGroupsProvider).when(
                            loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 56))],
                            error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                            data: (list) => list.isEmpty
                                ? [
                                    Padding(
                                      padding: const EdgeInsets.symmetric(horizontal: Space.s4),
                                      child: Text('Vous ne faites partie d\'aucun groupe. Créez-en un ou rejoignez un groupe visible.', style: text.bodySmall),
                                    ),
                                  ]
                                : [for (final c in list) _CommunityRow(c)],
                          ),
                      Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s5, Space.s4, 0), child: Text('Trouver un groupe', style: text.titleMedium)),
                      search,
                      Padding(
                        padding: const EdgeInsets.symmetric(horizontal: Space.s4),
                        child: Text('Les groupes secrets n\'apparaissent jamais ici : on y entre seulement sur invitation.', style: text.bodySmall),
                      ),
                      ...ref.watch(_groupSearchProvider(_q)).when(
                            loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 56))],
                            error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                            data: (list) => list.isEmpty
                                ? [const EmptyState(icon: Icons.groups_outlined, title: 'Aucun groupe visible ne correspond')]
                                : [for (final c in list) _CommunityRow(c)],
                          ),
                    ])
                  : Column(children: [
                      search,
                      Expanded(
                        child: AsyncView(
                          value: ref.watch(_clubsProvider(_q)).whenData((p) => p.items),
                          onRetry: () => ref.invalidate(_clubsProvider(_q)),
                          builder: (items) => items.isEmpty
                              ? ListView(children: const [EmptyState(icon: Icons.groups_outlined, title: 'Aucun club trouvé')])
                              : ListView(padding: const EdgeInsets.only(bottom: 96), children: [for (final c in items) _CommunityRow(c)]),
                        ),
                      ),
                    ]),
            ),
    );
  }
}

extension<T> on T {
  R let<R>(R Function(T) f) => f(this);
}

class _CommunityRow extends StatelessWidget {
  const _CommunityRow(this.c);
  final CommunitySummary c;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final meta = [
      if (c.category != null) clubCategoryLabels[c.category] ?? '',
      if (c.kind == CommunityKind.groupe) c.visibility == GroupVisibility.secret ? 'Secret' : 'Visible',
      c.kind == CommunityKind.club ? '${c.followerCount} abonné${c.followerCount > 1 ? 's' : ''}' : '${c.memberCount} membre${c.memberCount > 1 ? 's' : ''}',
    ].join(' · ');
    return Material(
      color: t.surface,
      child: ListTile(
        shape: Border(bottom: BorderSide(color: t.border)),
        leading: PersonAvatar(name: c.name, url: c.imageUrl, size: 44),
        title: Text(c.name, style: const TextStyle(fontWeight: FontWeight.w600)),
        subtitle: Text([meta, if (c.shortDescription.isNotEmpty) c.shortDescription].join('\n'), maxLines: 2, overflow: TextOverflow.ellipsis),
        isThreeLine: c.shortDescription.isNotEmpty,
        trailing: c.iFollow ? Icon(Icons.check_circle, color: t.mint, size: 20) : null,
        onTap: () => context.push(communityPath(c)),
      ),
    );
  }
}

typedef CommunitySlug = ({bool club, String slug});

final communityProvider = FutureProvider.autoDispose.family<CommunityDetail, CommunitySlug>((ref, k) {
  final api = ref.read(apiProvider).communities;
  return guard(k.club ? api.getClubBySlug(slug: k.slug) : api.getGroupBySlug(slug: k.slug));
});
final _communityPostsProvider = FutureProvider.autoDispose.family<PostPage, String>((ref, id) => guard(ref.read(apiProvider).communities.listCommunityPosts(id: id)));

/// Un club ou un groupe (comme le site) : suivre, « Je suis membre », demander à rejoindre, accepter une
/// invitation, quitter ; publier ; onglets Publications, Membres, À propos ; « Gérer » pour l'équipe.
class CommunityDetailPage extends ConsumerStatefulWidget {
  const CommunityDetailPage({super.key, required this.club, required this.slug});
  final bool club;
  final String slug;

  @override
  ConsumerState<CommunityDetailPage> createState() => _CommunityDetailPageState();
}

class _CommunityDetailPageState extends ConsumerState<CommunityDetailPage> {
  String _tab = 'posts';
  bool _busy = false;

  CommunitySlug get _key => (club: widget.club, slug: widget.slug);

  Future<void> _run(Future<Object?> Function(CommunitiesClient api) call, [String? done]) async {
    setState(() => _busy = true);
    try {
      await guard(call(ref.read(apiProvider).communities));
      ref.invalidate(communityProvider(_key));
      ref.invalidate(feedProvider);
      if (mounted && done != null) showToast(context, done);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _declare(CommunityDetail d) async {
    final position = TextEditingController();
    final ok = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Je suis membre'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(controller: position, maxLength: 60, decoration: const InputDecoration(labelText: 'Votre poste (facultatif)', hintText: 'Trésorier, chargé de communication…')),
          const Text('Un administrateur du club confirmera votre participation. Seuls les membres confirmés apparaissent sur la page du club et sur votre profil.'),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(dialog, false), child: const Text('Annuler')),
          FilledButton(onPressed: () => Navigator.pop(dialog, true), child: const Text('Envoyer')),
        ],
      ),
    );
    final value = position.text.trim();
    position.dispose();
    if (ok != true) return;
    await _run((api) => api.declareClubMembership(id: d.community.id, body: MembershipRequest(position: value.isEmpty ? null : value)), 'Demande envoyée au club.');
  }

  @override
  Widget build(BuildContext context) {
    final detail = ref.watch(communityProvider(_key));
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(
        title: Text(detail.value?.community.name ?? (widget.club ? 'Club' : 'Groupe')),
        actions: [
          if (detail.value case final d?) ..._menu(d),
        ],
      ),
      floatingActionButton: detail.value?.canPublish == true && _tab == 'posts'
          ? FloatingActionButton.extended(
              onPressed: () => context
                  .push('/publier/communaute/${detail.value!.community.id}?nom=${Uri.encodeComponent(detail.value!.community.name)}')
                  .then((_) => ref.invalidate(_communityPostsProvider(detail.value!.community.id))),
              icon: const Icon(Icons.edit_outlined),
              label: const Text('Publier'),
            )
          : null,
      body: AsyncView(
        value: detail,
        onRetry: () => ref.invalidate(communityProvider(_key)),
        builder: (d) {
          final c = d.community;
          final isClub = c.kind == CommunityKind.club;
          final active = c.status == CommunityStatus.actif;
          final pending = c.myMembership == Membership.declare || c.myMembership == Membership.demande;
          final role = roleLabel(c.myRole, c.kind) ?? (c.myMembership == Membership.confirme ? 'Membre' : null);
          return RefreshIndicator(
            onRefresh: () async {
              ref.invalidate(communityProvider(_key));
              ref.invalidate(_communityPostsProvider(c.id));
              ref.invalidate(communityPeopleProvider);
            },
            child: ListView(
              padding: const EdgeInsets.only(bottom: 96),
              children: [
                Container(
                  color: t.surface,
                  padding: const EdgeInsets.all(Space.s4),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Row(children: [
                      PersonAvatar(name: c.name, url: c.imageUrl, size: 64),
                      const SizedBox(width: Space.s4),
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(c.name, style: text.headlineSmall),
                          Text(
                            [
                              isClub ? clubCategoryLabels[c.category] ?? 'Club' : (c.visibility == GroupVisibility.secret ? 'Groupe secret' : 'Groupe visible'),
                              if (isClub) '${c.followerCount} abonné${c.followerCount > 1 ? 's' : ''}',
                              '${c.memberCount} membre${c.memberCount > 1 ? 's' : ''}',
                            ].join(' · '),
                            style: text.bodySmall,
                          ),
                          if (role != null)
                            Padding(
                              padding: const EdgeInsets.only(top: Space.s1),
                              child: Container(
                                padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
                                decoration: BoxDecoration(color: t.accentSoft, borderRadius: BorderRadius.circular(Radii.pill)),
                                child: Text(role, style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: t.accent)),
                              ),
                            ),
                        ]),
                      ),
                    ]),
                    if (!active) ...[const SizedBox(height: Space.s3), NoticeBox(c.status == CommunityStatus.enAttente ? 'En attente de validation par l\'administration.' : 'Indisponible pour le moment.', success: false)],
                    if (active) ...[
                      const SizedBox(height: Space.s3),
                      Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
                        if (isClub)
                          c.iFollow
                              ? OutlinedButton.icon(onPressed: _busy ? null : () => _run((api) => api.unfollowClub(id: c.id)), icon: const Icon(Icons.check, size: 18), label: const Text('Abonné'))
                              : FilledButton.icon(onPressed: _busy ? null : () => _run((api) => api.followClub(id: c.id)), icon: const Icon(Icons.add, size: 18), label: const Text('Suivre')),
                        if (isClub && c.myMembership == Membership.aucun && c.myRole == CommunityRole.aucun)
                          OutlinedButton(onPressed: _busy ? null : () => _declare(d), child: const Text('Je suis membre')),
                        if (!isClub && c.myMembership == Membership.aucun && d.rejoinBlockedUntil == null)
                          FilledButton(onPressed: _busy ? null : () => _run((api) => api.requestToJoinGroup(id: c.id), 'Demande envoyée.'), child: const Text('Demander à rejoindre')),
                        if (!isClub && c.myMembership == Membership.invite)
                          FilledButton(onPressed: _busy ? null : () => _run((api) => api.acceptGroupInvitation(id: c.id), 'Bienvenue dans le groupe.'), child: const Text('Accepter l\'invitation')),
                        if (pending) const Chip(label: Text('Demande envoyée')),
                        if (d.canManage)
                          OutlinedButton.icon(
                            onPressed: () => context.push('${communityPath(c)}/gerer').then((_) => ref.invalidate(communityProvider(_key))),
                            icon: const Icon(Icons.admin_panel_settings_outlined, size: 18),
                            label: const Text('Gérer'),
                          ),
                      ]),
                      if (!isClub && c.myMembership == Membership.aucun && d.rejoinBlockedUntil != null)
                        Padding(padding: const EdgeInsets.only(top: Space.s2), child: Text('Nouvelle demande possible le ${formatDate(d.rejoinBlockedUntil)}', style: text.bodySmall)),
                    ],
                  ]),
                ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s2),
                  child: SegmentedButton<String>(
                    segments: const [
                      ButtonSegment(value: 'posts', label: Text('Publications')),
                      ButtonSegment(value: 'members', label: Text('Membres')),
                      ButtonSegment(value: 'about', label: Text('À propos')),
                    ],
                    selected: {_tab},
                    showSelectedIcon: false,
                    onSelectionChanged: (s) => setState(() => _tab = s.first),
                  ),
                ),
                ...switch (_tab) {
                  'members' => _members(d),
                  'about' => _about(d),
                  _ => _posts(d),
                },
              ],
            ),
          );
        },
      ),
    );
  }

  List<Widget> _menu(CommunityDetail d) {
    final c = d.community;
    final isClub = c.kind == CommunityKind.club;
    final inside = c.myMembership == Membership.confirme || c.myRole != CommunityRole.aucun;
    final pending = c.myMembership == Membership.declare || c.myMembership == Membership.demande;
    final items = {
      if (pending) 'cancel': 'Annuler ma demande',
      if (!isClub && c.myMembership == Membership.invite) 'decline': 'Refuser l\'invitation',
      if (inside && c.myRole != CommunityRole.responsable) 'leave': isClub ? 'Quitter le club' : 'Quitter le groupe',
    };
    if (items.isEmpty || c.status != CommunityStatus.actif) return const [];
    return [
      PopupMenuButton<String>(
        tooltip: "Plus d'actions",
        onSelected: (a) async {
          switch (a) {
            case 'cancel':
              await _run((api) => api.cancelMembershipRequest(id: c.id).then((_) => null), 'Demande annulée.');
            case 'decline':
              await _run((api) => api.declineGroupInvitation(id: c.id));
            case 'leave':
              if (!await confirmAction(context, isClub ? 'Quitter ce club ?' : 'Quitter ce groupe ?', action: 'Quitter', danger: true)) return;
              await _run((api) => api.leaveCommunity(id: c.id).then((_) => null), isClub ? 'Vous avez quitté le club.' : 'Vous avez quitté le groupe.');
              if (mounted && !isClub && c.visibility == GroupVisibility.secret) context.pop();
          }
        },
        itemBuilder: (_) => [
          for (final e in items.entries) PopupMenuItem(value: e.key, child: Text(e.value, style: e.key == 'leave' ? TextStyle(color: context.tokens.danger) : null)),
        ],
      ),
    ];
  }

  List<Widget> _posts(CommunityDetail d) {
    if (!d.contentVisible) return const [EmptyState(icon: Icons.lock_outline, title: 'Contenu réservé aux membres')];
    final posts = ref.watch(_communityPostsProvider(d.community.id));
    return posts.when(
      loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 120, radius: 0))],
      error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
      data: (p) => p.items.isEmpty
          ? [const EmptyState(icon: Icons.article_outlined, title: 'Aucune publication pour le moment')]
          : [for (final dto in p.items) Padding(padding: const EdgeInsets.only(bottom: Space.s2), child: CommunityPostCard(dto.post))],
    );
  }

  List<Widget> _members(CommunityDetail d) {
    final people = ref.watch(communityPeopleProvider((id: d.community.id, status: null)));
    return people.when(
      loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 56))],
      error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
      data: (list) {
        final confirmed = list.where((p) => p.membership == Membership.confirme || p.role != CommunityRole.aucun).toList();
        final team = confirmed.where((p) => p.role != CommunityRole.aucun).toList();
        final members = confirmed.where((p) => p.role == CommunityRole.aucun).toList();
        return [
          if (team.isNotEmpty) PeopleList(title: d.community.kind == CommunityKind.club ? 'Équipe' : 'Administration', people: team, kind: d.community.kind),
          PeopleList(title: 'Membres (${members.length})', people: members, kind: d.community.kind, empty: 'Aucun membre confirmé pour l\'instant.'),
        ];
      },
    );
  }

  List<Widget> _about(CommunityDetail d) {
    final text = Theme.of(context).textTheme;
    return [
      Padding(
        padding: const EdgeInsets.all(Space.s4),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          if (d.description.isNotEmpty) Text(d.description),
          const SizedBox(height: Space.s4),
          if (d.contact != null) Text('Contact : ${d.contact}', style: text.bodyMedium),
          Text('Créé le ${formatDate(d.createdAt)}', style: text.bodySmall),
          if (d.community.kind == CommunityKind.groupe)
            Text(d.community.visibility == GroupVisibility.secret ? 'Secret (sur invitation)' : 'Visible (sur demande)', style: text.bodySmall),
        ]),
      ),
    ];
  }
}

final _postProvider = FutureProvider.autoDispose.family<PostDto, String>((ref, id) => guard(ref.read(apiProvider).posts.getPost(id: id)));

/// Une publication de club ou de groupe, puis ses commentaires.
class CommunityPostPage extends ConsumerWidget {
  const CommunityPostPage({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final post = ref.watch(_postProvider(id));
    return Scaffold(
      appBar: AppBar(
        title: Text(post.value?.post.communityName ?? 'Publication'),
        actions: [
          if (post.value case final dto? when (dto.canReport && !dto.reportedByMe) || dto.canDelete)
            PopupMenuButton<String>(
              tooltip: "Plus d'actions",
              onSelected: (a) async {
                final api = ref.read(apiProvider);
                try {
                  if (a == 'report') {
                    final sent = await showReportSheet(
                      context,
                      title: 'Signaler cette publication',
                      send: (reason, comment) => guard(api.interactions.reportInteractionContent(
                          body: InteractionContentReport(content: ContentRef(module: 'Communities', type: 'Post', id: dto.post.id), reason: reason, comment: comment))),
                    );
                    if (sent) ref.invalidate(_postProvider(id));
                  } else {
                    if (!await confirmAction(context, 'Supprimer cette publication ?', action: 'Supprimer', danger: true)) return;
                    await guard(api.posts.deletePost(id: dto.post.id));
                    ref.invalidate(feedProvider);
                    if (!context.mounted) return;
                    showToast(context, 'Publication supprimée.');
                    context.pop();
                  }
                } catch (e) {
                  if (context.mounted) showToast(context, e.toString());
                }
              },
              itemBuilder: (_) => [
                if (dto.canReport && !dto.reportedByMe) const PopupMenuItem(value: 'report', child: Text('Signaler')),
                if (dto.canDelete) PopupMenuItem(value: 'delete', child: Text('Supprimer', style: TextStyle(color: context.tokens.danger))),
              ],
            ),
        ],
      ),
      body: AsyncView(
        value: post,
        onRetry: () => ref.invalidate(_postProvider(id)),
        builder: (dto) => ListView(
          padding: const EdgeInsets.only(bottom: Space.s7),
          children: [
            CommunityPostCard(dto.post, full: true),
            const SizedBox(height: Space.s2),
            CommentsSection(module: 'Communities', type: 'Post', id: dto.post.id, closedText: 'Les commentaires sont fermés pour cette publication.'),
          ],
        ),
      ),
    );
  }
}
