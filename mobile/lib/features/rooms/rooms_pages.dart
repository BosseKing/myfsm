import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import '../timetable/session_card.dart' show KindPill;

/// Salles libres activées (ROOM_OCCUPANCY_ENABLED) : comme le web, la liste des filtres répond seulement si
/// la fonction est active ; sinon l'appli n'affiche pas les salles.
final roomsEnabledProvider = FutureProvider<bool>((ref) async {
  try {
    await guard(ref.read(apiProvider).rooms.getRoomFilters());
    return true;
  } catch (_) {
    return false;
  }
});

final _roomsNowProvider = FutureProvider.autoDispose<RoomsNowResponse>((ref) async {
  final timer = Timer(const Duration(minutes: 1), ref.invalidateSelf);
  ref.onDispose(timer.cancel);
  return guard(ref.read(apiProvider).rooms.getRoomsNow());
});

final _roomProvider = FutureProvider.autoDispose.family<RoomDetailResponse, String>((ref, key) => guard(ref.read(apiProvider).rooms.getRoom(key: key)));

String _typeLabel(RoomType t) => switch (t) {
      RoomType.amphi => 'Amphi',
      RoomType.labo => 'Labo',
      _ => 'Salle',
    };

String? _floorLabel(int? f) => f == null ? null : (f == 0 ? 'rez-de-chaussée' : (f == 1 ? '1er étage' : '${f}e étage'));

String roomMeta(RoomDto r) => [
      if (r.building != null) r.building!,
      _typeLabel(r.type),
      ?_floorLabel(r.floor),
      if (r.capacity != null) '${r.capacity} places',
    ].join(' · ');

/// Messages pour les journées sans liste de salles (jamais de faux « libre »), comme le web.
({String title, String text})? _statusMessage(RoomDayStatus s, String? firstStart, String? closure) => switch (s) {
      RoomDayStatus.beforeHours => (
          title: "Les cours n'ont pas encore commencé",
          text: firstStart != null ? 'Premier créneau à $firstStart.' : 'Revenez au début des cours.'
        ),
      RoomDayStatus.afterHours => (title: "Les cours sont terminés pour aujourd'hui", text: 'Revenez demain pendant les cours.'),
      RoomDayStatus.noClassDay => (
          title: "Pas de cours aujourd'hui",
          text: "Le dimanche, l'emploi du temps ne prévoit aucun cours : les salles ne sont pas listées."
        ),
      RoomDayStatus.outOfPeriod => (
          title: "Hors période de l'emploi du temps",
          text: "Examens ou vacances : aucun cours publié pour cette date, donc aucune salle n'est annoncée libre."
        ),
      RoomDayStatus.closed => (title: closure ?? 'Jour sans cours', text: "L'administration a indiqué qu'il n'y a pas cours ce jour-là."),
      RoomDayStatus.notSynced => (title: 'Emploi du temps pas encore disponible', text: 'Il sera récupéré lors de la prochaine synchronisation.'),
      _ => null,
    };

IconData _roomIcon(RoomType t) => switch (t) {
      RoomType.amphi => Icons.groups_outlined,
      RoomType.labo => Icons.computer_outlined,
      _ => Icons.meeting_room_outlined,
    };

/// Salles libres maintenant (lecture seule) : créneau en cours, mes salles, liste filtrable par bâtiment et type.
class RoomsPage extends ConsumerStatefulWidget {
  const RoomsPage({super.key});

  @override
  ConsumerState<RoomsPage> createState() => _RoomsPageState();
}

class _RoomsPageState extends ConsumerState<RoomsPage> {
  String? _building;
  RoomType? _type;

  @override
  Widget build(BuildContext context) {
    final now = ref.watch(_roomsNowProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('Salles libres')),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(_roomsNowProvider.future),
        child: now.when(
          loading: () => ListView(children: [for (var i = 0; i < 6; i++) const Padding(padding: EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, 0), child: Skeleton(height: 56, radius: 0))]),
          error: (e, _) => ListView(padding: const EdgeInsets.all(Space.s4), children: [ErrorBox(e, onRetry: () => ref.invalidate(_roomsNowProvider))]),
          data: _content,
        ),
      ),
    );
  }

  Widget _content(RoomsNowResponse d) {
    final t = context.tokens;
    final message = _statusMessage(d.status, d.period?.start, d.closureLabel);
    if (message != null) {
      return ListView(children: [
        EmptyState(icon: d.status == RoomDayStatus.closed ? Icons.event_busy_outlined : Icons.schedule, title: message.title, text: message.text),
      ]);
    }
    final buildings = {for (final r in d.rooms) ?r.room.building}.toList()..sort();
    final shown = d.rooms.where((r) => (_building == null || r.room.building == _building) && (_type == null || r.room.type == _type)).toList();
    return ListView(
      padding: const EdgeInsets.only(bottom: Space.s7),
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2),
          child: Row(children: [
            CircleAvatar(radius: 4, backgroundColor: t.mint),
            const SizedBox(width: Space.s2),
            Expanded(
              child: Text.rich(TextSpan(children: [
                TextSpan(text: '${formatLongDay(d.date)} · ${d.time} · créneau '),
                TextSpan(text: '${d.period!.start} – ${d.period!.end}', style: const TextStyle(fontWeight: FontWeight.w700)),
              ])),
            ),
          ]),
        ),
        if (d.favorites.isNotEmpty) ...[
          const _Title('Mes salles'),
          SizedBox(
            height: 92,
            child: ListView.separated(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(horizontal: Space.s4),
              itemCount: d.favorites.length,
              separatorBuilder: (_, _) => const SizedBox(width: Space.s2),
              itemBuilder: (_, i) => _FavoriteCard(d.favorites[i]),
            ),
          ),
        ],
        _Title('${d.rooms.length} salle${d.rooms.length > 1 ? 's' : ''} libre${d.rooms.length > 1 ? 's' : ''} maintenant'),
        _ChipRow(children: [
          ChoiceChip(label: const Text('Tous les bâtiments'), selected: _building == null, onSelected: (_) => setState(() => _building = null)),
          for (final b in buildings) ChoiceChip(label: Text(b), selected: _building == b, onSelected: (_) => setState(() => _building = b)),
        ]),
        _ChipRow(children: [
          ChoiceChip(label: const Text('Tous les types'), selected: _type == null, onSelected: (_) => setState(() => _type = null)),
          for (final ty in [RoomType.salle, RoomType.amphi, RoomType.labo])
            ChoiceChip(label: Text(_typeLabel(ty)), selected: _type == ty, onSelected: (_) => setState(() => _type = ty)),
        ]),
        if (shown.isEmpty)
          const EmptyState(icon: Icons.place_outlined, title: 'Aucune salle libre avec ces filtres', text: 'Essayez un autre bâtiment ou type.')
        else
          Card(
            margin: const EdgeInsets.symmetric(horizontal: Space.s4),
            child: Column(children: [
              for (var i = 0; i < shown.length; i++) ...[
                if (i > 0) Divider(height: 1, color: t.border),
                _FreeRoomRow(shown[i]),
              ],
            ]),
          ),
      ],
    );
  }
}

class _Title extends StatelessWidget {
  const _Title(this.text);
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2),
        child: Text(text, style: Theme.of(context).textTheme.titleMedium),
      );
}

class _ChipRow extends StatelessWidget {
  const _ChipRow({required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => SizedBox(
        height: 48,
        child: ListView.separated(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s1),
          itemCount: children.length,
          separatorBuilder: (_, _) => const SizedBox(width: Space.s2),
          itemBuilder: (_, i) => children[i],
        ),
      );
}

class _FavoriteCard extends StatelessWidget {
  const _FavoriteCard(this.f);
  final FavoriteRoomDto f;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return InkWell(
      onTap: () => context.push('/salles/${Uri.encodeComponent(f.room.key)}'),
      child: Container(
        width: 170,
        padding: const EdgeInsets.all(Space.s3),
        decoration: BoxDecoration(color: f.free ? t.mintSoft : t.coralSoft),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(f.room.name, style: const TextStyle(fontWeight: FontWeight.w700), overflow: TextOverflow.ellipsis),
          Text(f.free ? 'Libre' : 'Occupée', style: TextStyle(color: f.free ? t.mintInk : t.coralInk, fontWeight: FontWeight.w700)),
          Text(
            f.free ? (f.until != null ? "jusqu'à ${f.until}" : "jusqu'à la fin de la journée") : '${f.subject != null ? '${f.subject} · ' : ''}jusqu\'à ${f.until}',
            style: Theme.of(context).textTheme.bodySmall,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
        ]),
      ),
    );
  }
}

class _FreeRoomRow extends StatelessWidget {
  const _FreeRoomRow(this.r);
  final FreeRoomDto r;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return ListTile(
      onTap: () => context.push('/salles/${Uri.encodeComponent(r.room.key)}'),
      leading: CircleAvatar(backgroundColor: t.accentSoft, child: Icon(_roomIcon(r.room.type), size: 20, color: t.accent)),
      title: Wrap(spacing: Space.s2, crossAxisAlignment: WrapCrossAlignment.center, children: [
        Text(r.room.name, style: const TextStyle(fontWeight: FontWeight.w700)),
        if (r.isFavorite) _Badge('Épinglée', t.accentSoft, t.accent),
        if (r.reportCount > 0) _Badge('Signalée occupée (${r.reportCount})', t.sunSoft, t.sunInk),
      ]),
      subtitle: Text(roomMeta(r.room)),
      trailing: Column(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.end, children: [
        Text(r.freeUntil != null ? "jusqu'à ${r.freeUntil}" : 'toute la journée', style: const TextStyle(fontWeight: FontWeight.w700)),
        Text('libre', style: Theme.of(context).textTheme.bodySmall),
      ]),
    );
  }
}

class _Badge extends StatelessWidget {
  const _Badge(this.text, this.bg, this.fg);
  final String text;
  final Color bg, fg;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 1),
        decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(Radii.pill)),
        child: Text(text, style: TextStyle(color: fg, fontSize: 11, fontWeight: FontWeight.w700)),
      );
}

/// Une salle (lecture seule) : libre ou occupée maintenant, et sa journée créneau par créneau.
class RoomPage extends ConsumerStatefulWidget {
  const RoomPage({super.key, required this.roomKey});
  final String roomKey;

  @override
  ConsumerState<RoomPage> createState() => _RoomPageState();
}

class _RoomPageState extends ConsumerState<RoomPage> {
  int? _day;

  @override
  Widget build(BuildContext context) {
    final detail = ref.watch(_roomProvider(widget.roomKey));
    return Scaffold(
      appBar: AppBar(title: Text(detail.value?.room.name ?? 'Salle')),
      body: detail.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (e, _) => ListView(padding: const EdgeInsets.all(Space.s4), children: [ErrorBox(e, onRetry: () => ref.invalidate(_roomProvider(widget.roomKey)))]),
        data: _content,
      ),
    );
  }

  Widget _content(RoomDetailResponse d) {
    final t = context.tokens;
    final todayIndex = d.days.indexWhere((x) => sameDay(x.date, d.today));
    final index = (_day ?? (todayIndex < 0 ? 0 : todayIndex)).clamp(0, d.days.isEmpty ? 0 : d.days.length - 1);
    final day = d.days.isEmpty ? null : d.days[index];
    final free = d.now.freeNow;
    return ListView(
      padding: const EdgeInsets.only(bottom: Space.s7),
      children: [
        Container(
          color: t.surface,
          padding: const EdgeInsets.all(Space.s4),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(roomMeta(d.room), style: Theme.of(context).textTheme.bodySmall),
            const SizedBox(height: Space.s3),
            if (d.now.period != null)
              Container(
                padding: const EdgeInsets.symmetric(horizontal: Space.s3, vertical: Space.s2),
                decoration: BoxDecoration(color: free ? t.mintSoft : t.coralSoft),
                child: Text(
                  '${free ? 'Libre' : 'Occupée'} maintenant · créneau ${d.now.period!.start} – ${d.now.period!.end}'
                  '${d.now.reportCount > 0 ? ' · signalée occupée (${d.now.reportCount})' : ''}',
                  style: TextStyle(color: free ? t.mintInk : t.coralInk, fontWeight: FontWeight.w700),
                ),
              ),
          ]),
        ),
        if (d.days.isNotEmpty)
          SizedBox(
            height: 56,
            child: ListView.separated(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2),
              itemCount: d.days.length,
              separatorBuilder: (_, _) => const SizedBox(width: Space.s2),
              itemBuilder: (_, i) => ChoiceChip(
                label: Text('${formatWeekday(d.days[i].date)} ${d.days[i].date.day}'),
                selected: i == index,
                onSelected: (_) => setState(() => _day = i),
              ),
            ),
          ),
        if (day != null) ...[
          Padding(
            padding: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, Space.s2),
            child: Text(formatLongDay(day.date), style: Theme.of(context).textTheme.titleLarge),
          ),
          if (day.closure != null)
            EmptyState(icon: Icons.event_busy_outlined, title: day.closure!)
          else if (!day.inPeriod)
            const EmptyState(icon: Icons.beach_access_outlined, title: "Hors période de l'emploi du temps")
          else
            for (final p in d.periods) _PeriodRow(period: p, session: day.sessions.where((s) => s.startPeriod <= p.number && p.number <= s.endPeriod).firstOrNull),
        ],
      ],
    );
  }
}

class _PeriodRow extends StatelessWidget {
  const _PeriodRow({required this.period, this.session});
  final RoomPeriodDto period;
  final RoomSessionDto? session;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final s = session;
    return Container(
      margin: const EdgeInsets.fromLTRB(Space.s4, 0, Space.s4, Space.s2),
      padding: const EdgeInsets.all(Space.s3),
      decoration: BoxDecoration(color: s == null ? t.mintSoft : t.surface, border: Border.all(color: s == null ? Colors.transparent : t.border)),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        SizedBox(
          width: 92,
          child: Text('${period.start} – ${period.end}', style: TextStyle(color: t.textSecondary, fontSize: FontSizes.sm, fontFeatures: const [FontFeature.tabularFigures()])),
        ),
        Expanded(
          child: s == null
              ? Text('Libre', style: TextStyle(color: t.mintInk, fontWeight: FontWeight.w700))
              : Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [Expanded(child: Text(s.subject, style: const TextStyle(fontWeight: FontWeight.w700))), KindPill(s.kind)]),
                  if (s.classes.isNotEmpty || s.teachers.isNotEmpty)
                    Text([...s.classes, ...s.teachers].join(' · '), style: Theme.of(context).textTheme.bodySmall),
                ]),
        ),
      ]),
    );
  }
}
