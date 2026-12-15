import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/media_image.dart';
import '../../core/widgets/markdown_view.dart';
import '../network/network_pages.dart' show NetworkActions, NetworkPostMenu;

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
    this.footer,
    this.menu,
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

  /// Barre d'actions en bas de la carte (J'aime, Commenter).
  final Widget? footer;

  /// Menu « ⋯ » (modifier, signaler, supprimer…).
  final Widget? menu;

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
                    if (menu != null) SizedBox(height: 32, child: menu),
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
              ?footer,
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
    Widget img(String u) => MediaImage(u, placeholder: const Skeleton(height: double.infinity, radius: 0));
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

/// Vidéo d'une publication : miniature 16:9 et bouton lecture ; s'ouvre dans YouTube ou le navigateur.
class _Video extends StatelessWidget {
  const _Video({required this.thumb, required this.link});
  final String? thumb, link;

  @override
  Widget build(BuildContext context) => AspectRatio(
        aspectRatio: 16 / 9,
        child: Material(
          color: Colors.black,
          child: InkWell(
            onTap: link == null ? null : () => openExternal(context, link!),
            child: Stack(fit: StackFit.expand, children: [
              if (thumb != null) MediaImage(thumb!),
              Center(
                child: Container(
                  width: 64,
                  height: 64,
                  decoration: const BoxDecoration(color: Colors.black54, shape: BoxShape.circle),
                  child: const Icon(Icons.play_arrow_rounded, color: Colors.white, size: 40, semanticLabel: 'Lire la vidéo'),
                ),
              ),
            ]),
          ),
        ),
      );
}

/// Texte d'une publication et ressources jointes (titre, type, matière ; un appui ouvre la ressource).
class _BodyWithResources extends StatelessWidget {
  const _BodyWithResources({required this.body, required this.resources, required this.full});
  final String body;
  final List<ResourceLink> resources;
  final bool full;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (body.isNotEmpty) MarkdownView(body, maxLines: full ? null : 8),
      for (final r in resources)
        Padding(
          padding: const EdgeInsets.only(top: Space.s2),
          child: Material(
            color: t.bgSubtle,
            borderRadius: BorderRadius.circular(Radii.sm),
            child: InkWell(
              borderRadius: BorderRadius.circular(Radii.sm),
              onTap: () => context.push('/ressources/${r.id}'),
              child: Padding(
                padding: const EdgeInsets.all(Space.s3),
                child: Row(children: [
                  Icon(Icons.menu_book_outlined, color: t.mintInk, size: 20),
                  const SizedBox(width: Space.s3),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(r.title, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                      Text('${r.subjectName} · ${r.program} ${levelLabel(r.level)}', maxLines: 1, overflow: TextOverflow.ellipsis, style: Theme.of(context).textTheme.bodySmall),
                    ]),
                  ),
                  const Icon(Icons.chevron_right, size: 20),
                ]),
              ),
            ),
          ),
        ),
    ]);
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
  const NetworkPostCard(this.p, {super.key, this.full = false});
  final NetworkPost p;

  /// Page de la publication : texte en entier ; sinon 8 lignes au plus.
  final bool full;

  @override
  Widget build(BuildContext context) {
    final visibility = p.visibility == NetworkVisibility.fsm ? 'Toute la FSM' : 'Mes connexions';
    return SocialCard(
      avatar: PersonAvatar(name: p.author.name, url: p.author.avatarUrl),
      title: p.author.name,
      badge: p.author.role == 'Enseignant' ? 'Enseignant' : null,
      subtitle: [if (p.author.classLabel != null) p.author.classLabel!, formatRelative(p.createdAt), visibility].join(' · '),
      isNew: p.isNew,
      onTap: full ? null : () => context.push('/reseau/publications/${p.id}'),
      media: p.images.isNotEmpty
          ? _Images([for (final i in p.images) i.url])
          : p.video == null
              ? null
              : _Video(
                  thumb: p.video!.source == 'YouTube' ? 'https://i.ytimg.com/vi/${p.video!.ref}/hqdefault.jpg' : null,
                  link: p.video!.source == 'YouTube' ? 'https://youtu.be/${p.video!.ref}' : p.video!.ref,
                ),
      stats: [
      ],
      footer: NetworkActions(post: p, onComment: full ? null : () => context.push('/reseau/publications/${p.id}')),
      menu: NetworkPostMenu(post: p),
      child: _BodyWithResources(body: p.body, resources: p.resources, full: full),
    );
  }
}

class CommunityPostCard extends StatelessWidget {
  const CommunityPostCard(this.p, {super.key, this.full = false});
  final FeedPost p;
  final bool full;

  @override
  Widget build(BuildContext context) {
    final images = [for (final i in p.images) i.url];
    final v = p.video;
    return SocialCard(
      avatar: PersonAvatar(name: p.communityName, url: p.communityImageUrl),
      title: p.communityName,
      subtitle: [p.communityKind == 'Club' ? 'Club' : 'Groupe', formatRelative(p.createdAt)].join(' · '),
      isNew: p.isNew,
      onTap: full ? null : () => context.push('/publications/${p.id}'),
      media: images.isNotEmpty
          ? _Images(images)
          : v == null
              ? null
              : _Video(thumb: v.thumbnailUrl, link: v.url ?? (v.source == 'YouTube' && v.ref != null ? 'https://youtu.be/${v.ref}' : v.ref)),
      stats: [
        if (p.event != null) _Stat(Icons.event_outlined, 'Événement · ${formatDateTime(p.event!.startsAt)}'),
        if (p.commentCount > 0) _Stat(Icons.chat_bubble_outline, '${p.commentCount} commentaire${p.commentCount > 1 ? 's' : ''}'),
      ],
      child: _BodyWithResources(body: p.body, resources: p.resources, full: full),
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
