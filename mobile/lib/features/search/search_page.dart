import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';

const _groupTitles = {
  SearchType.personnes: 'Personnes',
  SearchType.communautes: 'Clubs et groupes',
  SearchType.ressources: 'Ressources',
  SearchType.annonces: 'Annonces',
  SearchType.publications: 'Publications',
  SearchType.salles: 'Salles',
};

IconData _icon(SearchType t) => switch (t) {
      SearchType.personnes => Icons.person_outline,
      SearchType.communautes => Icons.groups_outlined,
      SearchType.ressources => Icons.menu_book_outlined,
      SearchType.annonces => Icons.campaign_outlined,
      SearchType.publications => Icons.article_outlined,
      SearchType.salles => Icons.meeting_room_outlined,
      _ => Icons.search,
    };

final _searchProvider = FutureProvider.autoDispose.family<SearchResponse, String>(
    (ref, q) => guard(ref.read(apiProvider).search.search(body: SearchQueryRequest(q: q, type: null, page: null))));

/// Recherche globale (mêmes règles que le site : rien de ce qui est interdit à l'utilisateur).
class SearchPage extends ConsumerStatefulWidget {
  const SearchPage({super.key});

  @override
  ConsumerState<SearchPage> createState() => _SearchPageState();
}

class _SearchPageState extends ConsumerState<SearchPage> {
  String _q = '';

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final result = _q.length < 2 ? null : ref.watch(_searchProvider(_q));
    return Scaffold(
      appBar: AppBar(
        titleSpacing: 0,
        title: TextField(
          autofocus: true,
          textInputAction: TextInputAction.search,
          decoration: const InputDecoration(hintText: 'Personnes, clubs, ressources, salles…', border: InputBorder.none, enabledBorder: InputBorder.none, focusedBorder: InputBorder.none, filled: false),
          onSubmitted: (v) => setState(() => _q = v.trim()),
        ),
      ),
      body: result == null
          ? const EmptyState(icon: Icons.search, title: 'Que cherchez-vous ?', text: 'Au moins 2 lettres.')
          : result.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (e, _) => Padding(padding: const EdgeInsets.all(Space.s4), child: ErrorBox(e)),
              data: (r) {
                final groups = r.groups.where((g) => g.items.isNotEmpty).toList();
                if (groups.isEmpty) return EmptyState(icon: Icons.search_off, title: 'Aucun résultat pour « $_q »');
                return ListView(
                  padding: const EdgeInsets.only(bottom: Space.s7),
                  children: [
                    for (final g in groups) ...[
                      Padding(
                        padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2),
                        child: Text(_groupTitles[g.type] ?? '', style: Theme.of(context).textTheme.titleMedium),
                      ),
                      for (final h in g.items)
                        Material(
                          color: t.surface,
                          child: ListTile(
                            shape: Border(bottom: BorderSide(color: t.border)),
                            leading: g.type == SearchType.personnes || g.type == SearchType.communautes
                                ? PersonAvatar(name: h.title, url: h.imageUrl, size: 40)
                                : CircleAvatar(backgroundColor: t.accentSoft, child: Icon(_icon(g.type), color: t.accent, size: 20)),
                            title: Text(h.title, style: const TextStyle(fontWeight: FontWeight.w600)),
                            subtitle: h.subtitle != null || h.excerpt != null ? Text(h.subtitle ?? h.excerpt!, maxLines: 2, overflow: TextOverflow.ellipsis) : null,
                            onTap: () => context.push(h.url.split('#').first),
                          ),
                        ),
                    ],
                  ],
                );
              },
            ),
    );
  }
}
