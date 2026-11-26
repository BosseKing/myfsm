import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/report_sheet.dart';
import '../comments/comments_section.dart';
import '../home/feed_cards.dart' show CommunityPostCard;
import '../home/feed_controller.dart' show feedProvider;

const _categoryLabels = {
  ClubCategory.culture: 'Culture',
  ClubCategory.sciences: 'Sciences',
  ClubCategory.sport: 'Sport',
  ClubCategory.entraide: 'Entraide',
  ClubCategory.engagement: 'Engagement',
  ClubCategory.loisirs: 'Loisirs',
  ClubCategory.autre: 'Autre',
};

String communityPath(CommunitySummary c) => '${c.kind == CommunityKind.club ? '/clubs' : '/groupes'}/${c.slug}';

final _clubsProvider = FutureProvider.autoDispose.family<CommunityPage, String>((ref, q) => guard(ref.read(apiProvider).communities.listClubs(q: q.isEmpty ? null : q)));
final _myGroupsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).communities.myGroups()));

/// Clubs de la faculté (recherche), ou mes groupes.
class CommunitiesPage extends ConsumerStatefulWidget {
  const CommunitiesPage({super.key, required this.groups});
  final bool groups;

  @override
  ConsumerState<CommunitiesPage> createState() => _CommunitiesPageState();
}

class _CommunitiesPageState extends ConsumerState<CommunitiesPage> {
  String _q = '';

  @override
  Widget build(BuildContext context) {
    final AsyncValue<List<CommunitySummary>> list = widget.groups ? ref.watch(_myGroupsProvider) : ref.watch(_clubsProvider(_q)).whenData((p) => p.items);
    return Scaffold(
      appBar: AppBar(title: Text(widget.groups ? 'Mes groupes' : 'Clubs')),
      body: Column(children: [
        if (!widget.groups)
          Padding(
            padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s2),
            child: TextField(
              decoration: const InputDecoration(hintText: 'Rechercher un club', prefixIcon: Icon(Icons.search), contentPadding: EdgeInsets.symmetric(vertical: 12)),
              onSubmitted: (v) => setState(() => _q = v.trim()),
            ),
          ),
        Expanded(
          child: AsyncView(
            value: list,
            onRetry: () => widget.groups ? ref.invalidate(_myGroupsProvider) : ref.invalidate(_clubsProvider(_q)),
            builder: (items) => items.isEmpty
                ? ListView(children: [
                    EmptyState(
                      icon: Icons.groups_outlined,
                      title: widget.groups ? "Vous n'êtes dans aucun groupe" : 'Aucun club trouvé',
                      text: widget.groups ? 'Les groupes de travail se créent sur le site.' : null,
                    ),
                  ])
                : ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [for (final c in items) _CommunityRow(c)]),
          ),
        ),
      ]),
    );
  }
}

class _CommunityRow extends StatelessWidget {
  const _CommunityRow(this.c);
  final CommunitySummary c;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final meta = [
      if (c.category != null) _categoryLabels[c.category] ?? '',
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

typedef _Slug = ({bool club, String slug});

final _communityProvider = FutureProvider.autoDispose.family<CommunityDetail, _Slug>((ref, k) {
  final api = ref.read(apiProvider).communities;
  return guard(k.club ? api.getClubBySlug(slug: k.slug) : api.getGroupBySlug(slug: k.slug));
});
final _communityPostsProvider = FutureProvider.autoDispose.family<PostPage, String>((ref, id) => guard(ref.read(apiProvider).communities.listCommunityPosts(id: id)));

/// Un club ou un groupe : logo, description, suivre, publications.
class CommunityDetailPage extends ConsumerWidget {
  const CommunityDetailPage({super.key, required this.club, required this.slug});
  final bool club;
  final String slug;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final key = (club: club, slug: slug);
    final detail = ref.watch(_communityProvider(key));
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(title: Text(detail.value?.community.name ?? (club ? 'Club' : 'Groupe'))),
      body: AsyncView(
        value: detail,
        onRetry: () => ref.invalidate(_communityProvider(key)),
        builder: (d) {
          final c = d.community;
          final posts = d.contentVisible ? ref.watch(_communityPostsProvider(c.id)) : null;
          Future<void> follow() async {
            try {
              final api = ref.read(apiProvider).communities;
              await guard(c.iFollow ? api.unfollowClub(id: c.id) : api.followClub(id: c.id));
              ref.invalidate(_communityProvider(key));
            } catch (e) {
              if (context.mounted) showToast(context, e.toString());
            }
          }

          return RefreshIndicator(
            onRefresh: () async {
              ref.invalidate(_communityProvider(key));
              ref.invalidate(_communityPostsProvider(c.id));
            },
            child: ListView(
              padding: const EdgeInsets.only(bottom: Space.s7),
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
                          Text(c.name, style: Theme.of(context).textTheme.headlineSmall),
                          Text(
                            [
                              c.kind == CommunityKind.club ? 'Club${c.category != null ? ' · ${_categoryLabels[c.category]}' : ''}' : 'Groupe',
                              c.kind == CommunityKind.club ? '${c.followerCount} abonnés' : '${c.memberCount} membres',
                            ].join(' · '),
                            style: Theme.of(context).textTheme.bodySmall,
                          ),
                        ]),
                      ),
                    ]),
                    if (d.description.isNotEmpty) ...[const SizedBox(height: Space.s3), Text(d.description)],
                    if (c.kind == CommunityKind.club) ...[
                      const SizedBox(height: Space.s4),
                      c.iFollow
                          ? OutlinedButton.icon(onPressed: follow, icon: const Icon(Icons.check, size: 18), label: const Text('Abonné'))
                          : FilledButton.icon(onPressed: follow, icon: const Icon(Icons.add, size: 18), label: const Text('Suivre')),
                    ],
                  ]),
                ),
                const SizedBox(height: Space.s2),
                if (posts == null)
                  const EmptyState(icon: Icons.lock_outline, title: 'Contenu réservé aux membres')
                else
                  ...posts.when(
                    loading: () => [const Padding(padding: EdgeInsets.all(Space.s4), child: Skeleton(height: 120, radius: 0))],
                    error: (e, _) => [Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e))],
                    data: (p) => p.items.isEmpty
                        ? [const EmptyState(icon: Icons.article_outlined, title: 'Aucune publication pour le moment')]
                        : [for (final dto in p.items) Padding(padding: const EdgeInsets.only(bottom: Space.s2), child: CommunityPostCard(dto.post))],
                  ),
              ],
            ),
          );
        },
      ),
    );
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
