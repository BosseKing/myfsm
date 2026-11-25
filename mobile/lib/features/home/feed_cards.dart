import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/markdown_view.dart';

const _categoryLabels = {
  AnnouncementCategory.information: 'Information',
  AnnouncementCategory.examen: 'Examen',
  AnnouncementCategory.changementEmploiDuTemps: "Changement d'emploi du temps",
  AnnouncementCategory.absence: 'Absence',
  AnnouncementCategory.evenement: 'Événement',
};

String? roleBadge(String role) => switch (role) {
      'Admin' => 'Administration',
      'Enseignant' => 'Enseignant',
      'Delegue' => 'Délégué',
      _ => null,
    };

String levelLabel(int level) => '$level${level == 1 ? 're' : 'e'} année';

/// Carte de publication au format unique du fil (comme le web) : avatar, auteur et badge, sous-titre gris,
/// contenu, compteurs. Carrée, sans ombre ; toute la carte ouvre le détail.
class SocialCard extends StatelessWidget {
  const SocialCard({
    super.key,
    required this.avatar,
    required this.title,
    required this.subtitle,
    required this.child,
    this.badge,
    this.isNew = false,
    this.stats = const [],
    this.media,
    this.onTap,
  });

  final Widget avatar;
  final String title;
  final String subtitle;
  final String? badge;
  final bool isNew;
  final Widget child;
  final Widget? media;
  final List<Widget> stats;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    return Material(
      color: t.surface,
      child: InkWell(
        onTap: onTap,
        child: Container(
          decoration: BoxDecoration(border: Border.symmetric(horizontal: BorderSide(color: t.border))),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s3),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    avatar,
                    const SizedBox(width: Space.s3),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Wrap(
                            crossAxisAlignment: WrapCrossAlignment.center,
                            spacing: Space.s2,
                            children: [
                              Text(title, style: text.titleMedium),
                              if (badge != null)
                                Container(
                                  padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 1),
                                  decoration: BoxDecoration(border: Border.all(color: t.border), borderRadius: BorderRadius.circular(Radii.pill)),
                                  child: Text(badge!, style: TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: t.textSecondary)),
                                ),
                            ],
                          ),
                          const SizedBox(height: 2),
                          Text(subtitle, style: text.bodySmall),
                        ],
                      ),
                    ),
                    if (isNew)
                      Container(
                        padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
                        decoration: BoxDecoration(color: t.accentSoft, borderRadius: BorderRadius.circular(Radii.pill)),
                        child: Text('Nouveau', style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: t.accent)),
                      ),
                  ],
                ),
              ),
              Padding(padding: const EdgeInsets.fromLTRB(Space.s4, 0, Space.s4, Space.s3), child: child),
              ?media,
              if (stats.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, Space.s3),
                  child: Wrap(spacing: Space.s4, runSpacing: Space.s1, children: stats),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Stat extends StatelessWidget {
  const _Stat(this.icon, this.text);
  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Row(mainAxisSize: MainAxisSize.min, children: [
      Icon(icon, size: 15, color: t.textSecondary),
      const SizedBox(width: 4),
      Text(text, style: TextStyle(fontSize: FontSizes.sm, color: t.textSecondary)),
    ]);
  }
}

/// Pastille « J'aime » (pouce centré dans le rond bleu) + nombre.
class _LikeStat extends StatelessWidget {
  const _LikeStat(this.count);
  final int count;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Row(mainAxisSize: MainAxisSize.min, children: [
      Container(
        width: 18,
        height: 18,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: t.accent, shape: BoxShape.circle),
        child: Icon(Icons.thumb_up, size: 10, color: t.onAccent),
      ),
      const SizedBox(width: 4),
      Text('$count', style: TextStyle(fontSize: FontSizes.sm, color: t.textSecondary)),
    ]);
  }
}

class IconAvatar extends StatelessWidget {
  const IconAvatar(this.icon, {super.key, this.size = 40});
  final IconData icon;
  final double size;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(color: t.accentSoft, shape: BoxShape.circle),
      child: Icon(icon, size: size * .45, color: t.accent),
    );
  }
}

/// Images d'une publication : une seule en pleine largeur, sinon une grille de 2 colonnes (4 au plus).
class _Images extends StatelessWidget {
  const _Images(this.urls);
  final List<String> urls;

  @override
  Widget build(BuildContext context) {
    final shown = urls.take(4).toList();
    Widget img(String u) => CachedNetworkImage(imageUrl: mediaUrl(u)!, fit: BoxFit.cover, placeholder: (_, _) => const Skeleton(height: double.infinity, radius: 0));
    if (shown.length == 1) return AspectRatio(aspectRatio: 4 / 3, child: img(shown.first));
    return GridView.count(
      crossAxisCount: 2,
      shrinkWrap: true,
      physics: const NeverScrollableScrollPhysics(),
      mainAxisSpacing: 2,
      crossAxisSpacing: 2,
      children: [
        for (var i = 0; i < shown.length; i++)
          Stack(fit: StackFit.expand, children: [
            img(shown[i]),
            if (i == 3 && urls.length > 4)
              Container(
                color: Colors.black54,
                alignment: Alignment.center,
                child: Text('+${urls.length - 4}', style: const TextStyle(color: Colors.white, fontSize: 24, fontWeight: FontWeight.w700)),
              ),
          ]),
      ],
    );
  }
}

class AnnouncementCard extends StatelessWidget {
  const AnnouncementCard(this.a, {super.key, this.isNew = false});
  final AnnouncementSummary a;
  final bool isNew;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return SocialCard(
      avatar: PersonAvatar(name: a.authorName),
      title: a.authorName,
      badge: roleBadge(a.authorRole.json as String),
      subtitle: [_categoryLabels[a.category] ?? '', if (a.targets.isNotEmpty) a.targets.join(', '), formatRelative(a.createdAt) + (a.editedAt != null ? ' · modifiée' : '')]
          .join(' · '),
      isNew: isNew,
      onTap: () => context.push('/annonces/${a.id}'),
      stats: [
        if (a.isPinned && a.pinnedUntil != null) _Stat(Icons.push_pin_outlined, 'Épinglée'),
        if (a.attachmentCount > 0) _Stat(Icons.attach_file, '${a.attachmentCount} pièce${a.attachmentCount > 1 ? 's' : ''} jointe${a.attachmentCount > 1 ? 's' : ''}'),
        if (a.commentCount > 0) _Stat(Icons.chat_bubble_outline, '${a.commentCount} commentaire${a.commentCount > 1 ? 's' : ''}'),
      ],
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(a.title, style: text.titleLarge),
          if (a.excerpt.isNotEmpty) ...[const SizedBox(height: Space.s1), Text(a.excerpt, style: text.bodySmall?.copyWith(fontSize: FontSizes.base), maxLines: 3, overflow: TextOverflow.ellipsis)],
        ],
      ),
    );
  }
}

class NetworkPostCard extends StatelessWidget {
  const NetworkPostCard(this.p, {super.key});
  final NetworkPost p;

  @override
  Widget build(BuildContext context) {
    final visibility = p.visibility == NetworkVisibility.fsm ? 'Toute la FSM' : 'Mes connexions';
    return SocialCard(
      avatar: PersonAvatar(name: p.author.name, url: p.author.avatarUrl),
      title: p.author.name,
      badge: p.author.role == 'Enseignant' ? 'Enseignant' : null,
      subtitle: [if (p.author.classLabel != null) p.author.classLabel!, formatRelative(p.createdAt), visibility].join(' · '),
      isNew: p.isNew,
      onTap: () => context.push('/reseau/publications/${p.id}'),
      media: p.images.isEmpty ? null : _Images([for (final i in p.images) i.url]),
      stats: [
        if (p.likeCount > 0) _LikeStat(p.likeCount),
        if (p.commentCount > 0) _Stat(Icons.chat_bubble_outline, '${p.commentCount} commentaire${p.commentCount > 1 ? 's' : ''}'),
        if (p.resources.isNotEmpty) _Stat(Icons.menu_book_outlined, '${p.resources.length} ressource${p.resources.length > 1 ? 's' : ''}'),
      ],
      child: p.body.isEmpty ? const SizedBox.shrink() : MarkdownView(p.body, maxLines: 8),
    );
  }
}

class CommunityPostCard extends StatelessWidget {
  const CommunityPostCard(this.p, {super.key});
  final FeedPost p;

  @override
  Widget build(BuildContext context) {
    final images = [for (final i in p.images) i.url, if (p.images.isEmpty && p.video?.thumbnailUrl != null) p.video!.thumbnailUrl!];
    return SocialCard(
      avatar: PersonAvatar(name: p.communityName, url: p.communityImageUrl),
      title: p.communityName,
      subtitle: [p.communityKind == 'Club' ? 'Club' : 'Groupe', formatRelative(p.createdAt)].join(' · '),
      isNew: p.isNew,
      onTap: () => context.push('/publications/${p.id}'),
      media: images.isEmpty ? null : _Images(images),
      stats: [
        if (p.event != null) _Stat(Icons.event_outlined, 'Événement · ${formatDateTime(p.event!.startsAt)}'),
        if (p.commentCount > 0) _Stat(Icons.chat_bubble_outline, '${p.commentCount} commentaire${p.commentCount > 1 ? 's' : ''}'),
      ],
      child: p.body.isEmpty ? const SizedBox.shrink() : MarkdownView(p.body, maxLines: 8),
    );
  }
}

class ResourceGroupCard extends StatelessWidget {
  const ResourceGroupCard(this.item, {super.key});
  final FeedItem item;

  @override
  Widget build(BuildContext context) {
    final g = item.resources!;
    final text = Theme.of(context).textTheme;
    return SocialCard(
      avatar: const IconAvatar(Icons.menu_book_outlined),
      title: 'Ressources',
      subtitle: '${g.program} ${levelLabel(g.level)} · ${formatRelative(item.at)}',
      isNew: item.isNew,
      onTap: () => context.push('/ressources/matiere/${g.subjectKey}?filiere=${g.program}&niveau=${g.level}'),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text('${g.count} ${g.count > 1 ? 'nouvelles ressources' : 'nouvelle ressource'} en ${g.subjectName}', style: text.titleLarge),
          if (g.latestTitles.isNotEmpty) ...[const SizedBox(height: Space.s1), Text(g.latestTitles.join(' · '), style: text.bodySmall)],
        ],
      ),
    );
  }
}
