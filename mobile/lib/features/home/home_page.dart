import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';
import '../shell/app_bar.dart';
import 'feed_cards.dart';
import 'feed_controller.dart';
import 'today_card.dart';

const _filters = [
  (FeedFilter.tout, 'Tout'),
  (FeedFilter.reseau, 'Réseau'),
  (FeedFilter.annonces, 'Annonces'),
  (FeedFilter.ressources, 'Ressources'),
  (FeedFilter.communautes, 'Clubs & groupes'),
];

/// Accueil : « Aujourd'hui » (étudiants), puis le fil avec ses filtres, chargé au fil du défilement.
class HomePage extends ConsumerStatefulWidget {
  const HomePage({super.key});

  @override
  ConsumerState<HomePage> createState() => _HomePageState();
}

class _HomePageState extends ConsumerState<HomePage> {
  FeedFilter _filter = FeedFilter.tout;

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(currentUserProvider);
    final feed = ref.watch(feedProvider(_filter));
    return Scaffold(
      appBar: const MainAppBar(),
      body: RefreshIndicator(
        onRefresh: () async {
          ref.invalidate(feedProvider(_filter));
          await ref.read(feedProvider(_filter).future);
        },
        child: NotificationListener<ScrollNotification>(
          // Chargement de la page suivante à 600 px de la fin.
          onNotification: (n) {
            if (n.metrics.extentAfter < 600) ref.read(feedProvider(_filter).notifier).loadMore();
            return false;
          },
          child: CustomScrollView(
            slivers: [
              if (user.isLimited) const SliverToBoxAdapter(child: _VerifyBanner()),
              if (user.isStudent) const SliverToBoxAdapter(child: TodayCard()),
              const SliverToBoxAdapter(child: SizedBox(height: Space.s2)),
              SliverToBoxAdapter(child: _Filters(value: _filter, onChanged: (f) => setState(() => _filter = f))),
              ...feed.when(
                loading: () => [
                  SliverList.separated(
                    itemCount: 3,
                    separatorBuilder: (_, _) => const SizedBox(height: Space.s2),
                    itemBuilder: (_, _) => const Skeleton(height: 160, radius: 0),
                  ),
                ],
                error: (e, _) => [SliverPadding(padding: const EdgeInsets.all(Space.s4), sliver: SliverToBoxAdapter(child: ErrorBox(e, onRetry: () => ref.invalidate(feedProvider(_filter)))))],
                data: (s) => _feedSlivers(s, user),
              ),
            ],
          ),
        ),
      ),
    );
  }

  List<Widget> _feedSlivers(FeedState s, CurrentUserResponse user) {
    if (s.items.isEmpty && s.pinned.isEmpty) {
      return [
        SliverToBoxAdapter(
          child: EmptyState(
            icon: Icons.dynamic_feed_outlined,
            title: 'Rien de neuf pour l\'instant',
            text: switch (_filter) {
              FeedFilter.reseau => 'Les publications de vos connexions et celles partagées avec toute la FSM apparaîtront ici.',
              FeedFilter.communautes => 'Suivez des clubs ou rejoignez des groupes pour voir leurs publications ici.',
              FeedFilter.ressources when !s.hasClass => "Les nouvelles ressources s'affichent pour les étudiants, selon leur filière et leur niveau.",
              _ => 'Les annonces de votre classe et les nouvelles ressources de votre promo apparaîtront ici.',
            },
          ),
        ),
      ];
    }
    Widget item(FeedItem i) => i.announcement != null
        ? AnnouncementCard(i.announcement!, isNew: i.isNew)
        : i.post != null
            ? CommunityPostCard(i.post!)
            : i.networkPost != null
                ? NetworkPostCard(i.networkPost!)
                : i.resources != null
                    ? ResourceGroupCard(i)
                    : const SizedBox.shrink(); // type inconnu (version plus récente de l'API) : ignoré
    return [
      if (s.pinned.isNotEmpty) ...[
        const SliverToBoxAdapter(child: _SectionTitle(Icons.push_pin_outlined, 'Épinglées')),
        SliverList.separated(
          itemCount: s.pinned.length,
          separatorBuilder: (_, _) => const SizedBox(height: Space.s2),
          itemBuilder: (_, i) => AnnouncementCard(s.pinned[i], isNew: s.pinned[i].isNew),
        ),
        const SliverToBoxAdapter(child: SizedBox(height: Space.s2)),
      ],
      SliverList.separated(
        itemCount: s.items.length,
        separatorBuilder: (_, _) => const SizedBox(height: Space.s2),
        itemBuilder: (_, i) => item(s.items[i]),
      ),
      SliverToBoxAdapter(
        child: Padding(
          padding: const EdgeInsets.symmetric(vertical: Space.s5),
          child: Center(
            child: s.loadingMore
                ? const CircularProgressIndicator()
                : s.moreError != null
                    ? TextButton(onPressed: () => ref.read(feedProvider(_filter).notifier).loadMore(), child: const Text('Réessayer'))
                    : s.hasMore
                        ? const SizedBox(height: 24)
                        : Text('Vous êtes à jour.', style: Theme.of(context).textTheme.bodySmall),
          ),
        ),
      ),
    ];
  }
}

class _Filters extends StatelessWidget {
  const _Filters({required this.value, required this.onChanged});
  final FeedFilter value;
  final ValueChanged<FeedFilter> onChanged;

  @override
  Widget build(BuildContext context) => SizedBox(
        height: 52,
        child: ListView.separated(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2),
          itemCount: _filters.length,
          separatorBuilder: (_, _) => const SizedBox(width: Space.s2),
          itemBuilder: (_, i) {
            final (key, label) = _filters[i];
            return ChoiceChip(label: Text(label), selected: key == value, onSelected: (_) => onChanged(key));
          },
        ),
      );
}

class _SectionTitle extends StatelessWidget {
  const _SectionTitle(this.icon, this.text);
  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, Space.s2),
      child: Row(children: [
        Icon(icon, size: 16, color: t.textSecondary),
        const SizedBox(width: Space.s1),
        Text(text, style: TextStyle(color: t.textSecondary, fontWeight: FontWeight.w600, fontSize: FontSizes.sm)),
      ]),
    );
  }
}

/// Compte limité : invitation à vérifier l'adresse universitaire.
class _VerifyBanner extends StatelessWidget {
  const _VerifyBanner();

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Container(
      color: t.sunSoft,
      padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s2, Space.s3),
      child: Row(children: [
        Expanded(
          child: Text('Accès limité. Confirmez votre adresse @fsm.u-monastir.tn pour profiter de tout myFsm.',
              style: TextStyle(color: t.sunInk, fontWeight: FontWeight.w500)),
        ),
        TextButton(onPressed: () => context.push('/verification'), child: const Text('Vérifier')),
      ]),
    );
  }
}
