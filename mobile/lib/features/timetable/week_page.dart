import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import 'session_card.dart';
import 'timetable_repository.dart';

/// Emploi du temps de ma classe : un jour à la fois (glisser pour changer de jour), semaine précédente /
/// suivante, lisible hors connexion (« Mis à jour le … »).
class WeekPage extends ConsumerStatefulWidget {
  const WeekPage({super.key});

  @override
  ConsumerState<WeekPage> createState() => _WeekPageState();
}

class _WeekPageState extends ConsumerState<WeekPage> {
  String? _week; // null : semaine en cours
  int? _day;
  late Timer _tick;

  @override
  void initState() {
    super.initState();
    // Fait avancer « en cours / passé » et la ligne de l'heure.
    _tick = Timer.periodic(const Duration(seconds: 30), (_) => setState(() {}));
  }

  @override
  void dispose() {
    _tick.cancel();
    super.dispose();
  }

  void _goWeek(DateTime monday) => setState(() {
        _week = weekParam(monday);
        _day = 0;
      });

  @override
  Widget build(BuildContext context) {
    final result = ref.watch(timetableProvider(_week));
    final now = nowInTunis();
    final data = result.value?.data;
    final monday = data?.week?.monday;
    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(monday != null ? formatWeekRange(monday) : 'Emploi du temps'),
            if (data?.group != null)
              Text(
                [data!.group!.fullName, if (data.week != null && data.status == MyTimetableStatus.available) 'Semaine ${data.week!.parity.json}'].join(' · '),
                style: Theme.of(context).textTheme.bodySmall,
              ),
          ],
        ),
        actions: [
          IconButton(
            tooltip: 'Semaine précédente',
            onPressed: monday == null ? null : () => _goWeek(monday.subtract(const Duration(days: 7))),
            icon: const Icon(Icons.chevron_left),
          ),
          IconButton(tooltip: "Aujourd'hui", onPressed: () => setState(() => _week = _day = null), icon: const Icon(Icons.today_outlined)),
          IconButton(
            tooltip: 'Semaine suivante',
            onPressed: monday == null ? null : () => _goWeek(monday.add(const Duration(days: 7))),
            icon: const Icon(Icons.chevron_right),
          ),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(timetableProvider(_week).future),
        child: result.when(
          loading: () => ListView(padding: const EdgeInsets.all(Space.s4), children: [
            for (var i = 0; i < 4; i++) const Padding(padding: EdgeInsets.only(bottom: Space.s3), child: Skeleton(height: 84, radius: 0)),
          ]),
          error: (e, _) => ListView(padding: const EdgeInsets.all(Space.s4), children: [ErrorBox(e, onRetry: () => ref.invalidate(timetableProvider(_week)))]),
          data: (r) => _content(r, now),
        ),
      ),
    );
  }

  Widget _content(TimetableResult r, ({DateTime date, int minutes}) now) {
    final data = r.data;
    if (data.status != MyTimetableStatus.available || data.days.isEmpty) {
      return ListView(children: [TimetableStatusMessage(data, onGoToWeek: _goWeek)]);
    }
    final todayIndex = data.days.indexWhere((d) => sameDay(d.date, data.week?.today ?? now.date));
    final index = (_day ?? (todayIndex < 0 ? 0 : todayIndex)).clamp(0, data.days.length - 1);
    final day = data.days[index];
    final isToday = sameDay(day.date, now.date);
    return GestureDetector(
      // Glisser à gauche / à droite : jour suivant / précédent.
      onHorizontalDragEnd: (d) {
        final v = d.primaryVelocity ?? 0;
        if (v.abs() < 300) return;
        setState(() => _day = (index + (v < 0 ? 1 : -1)).clamp(0, data.days.length - 1));
      },
      child: ListView(
        padding: const EdgeInsets.only(bottom: Space.s7),
        children: [
          if (r.cachedAt != null) _OfflineBanner(r.cachedAt!),
          _DayStrip(days: data.days, index: index, today: now.date, onSelect: (i) => setState(() => _day = i)),
          Padding(
            padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(formatLongDay(day.date), style: Theme.of(context).textTheme.titleLarge),
                if (day.sessions.isNotEmpty)
                  Text('${day.sessions.length} cours · ${day.sessions.first.start} – ${day.sessions.last.end}', style: Theme.of(context).textTheme.bodySmall),
              ],
            ),
          ),
          if (day.closure != null)
            EmptyState(icon: Icons.event_busy_outlined, title: day.closure!, text: 'Pas de cours ce jour-là.')
          else if (!day.inPeriod)
            const EmptyState(icon: Icons.beach_access_outlined, title: "Hors période de l'emploi du temps", text: 'Examens ou vacances : aucun cours publié pour ce jour.')
          else if (day.sessions.isEmpty)
            const EmptyState(icon: Icons.free_breakfast_outlined, title: 'Pas de cours')
          else
            _Agenda(day: day, periods: data.periods, isToday: isToday, nowMinutes: now.minutes),
        ],
      ),
    );
  }
}

class _OfflineBanner extends StatelessWidget {
  const _OfflineBanner(this.at);
  final DateTime at;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Container(
      color: t.sunSoft,
      padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2),
      child: Row(children: [
        Icon(Icons.cloud_off_outlined, size: 18, color: t.sunInk),
        const SizedBox(width: Space.s2),
        Expanded(child: Text('Hors connexion · Mis à jour le ${formatDateTime(at)}', style: TextStyle(color: t.sunInk, fontWeight: FontWeight.w600, fontSize: FontSizes.sm))),
      ]),
    );
  }
}

class _DayStrip extends StatelessWidget {
  const _DayStrip({required this.days, required this.index, required this.today, required this.onSelect});
  final List<TimetableDayDto> days;
  final int index;
  final DateTime today;
  final ValueChanged<int> onSelect;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Container(
      color: t.surface,
      padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: Space.s2),
      child: Row(
        children: [
          for (var i = 0; i < days.length; i++)
            Expanded(
              child: InkWell(
                onTap: () => onSelect(i),
                borderRadius: BorderRadius.circular(Radii.sm),
                child: Container(
                  padding: const EdgeInsets.symmetric(vertical: Space.s2),
                  decoration: BoxDecoration(color: i == index ? t.accent : null, borderRadius: BorderRadius.circular(Radii.sm)),
                  child: Column(children: [
                    Text(formatWeekday(days[i].date),
                        style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: i == index ? t.onAccent : t.textSecondary)),
                    Text('${days[i].date.day}',
                        style: TextStyle(
                          fontFamily: Fonts.display,
                          fontSize: 18,
                          fontWeight: FontWeight.w700,
                          color: i == index ? t.onAccent : (sameDay(days[i].date, today) ? t.accent : t.text),
                        )),
                    Text(days[i].inPeriod ? (days[i].sessions.isEmpty ? '–' : '•' * days[i].sessions.length.clamp(0, 5)) : '–',
                        style: TextStyle(fontSize: 10, height: 1, color: i == index ? t.onAccent : t.textSecondary)),
                  ]),
                ),
              ),
            ),
        ],
      ),
    );
  }
}

/// Journée créneau par créneau : chaque cours, chaque créneau sans cours avec ses heures, et l'heure actuelle.
class _Agenda extends StatelessWidget {
  const _Agenda({required this.day, required this.periods, required this.isToday, required this.nowMinutes});
  final TimetableDayDto day;
  final List<TimetablePeriodDto> periods;
  final bool isToday;
  final int nowMinutes;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final byStart = <int, List<TimetableSessionDto>>{};
    for (final s in day.sessions) {
      byStart.putIfAbsent(s.startPeriod, () => []).add(s);
    }
    final items = <Widget>[];
    var nowShown = !isToday;
    Widget nowLine() => Padding(
          padding: const EdgeInsets.symmetric(vertical: Space.s2),
          child: Row(children: [
            Text(_hhmm(nowMinutes), style: TextStyle(color: t.danger, fontWeight: FontWeight.w700, fontSize: 12)),
            const SizedBox(width: Space.s2),
            Expanded(child: Container(height: 2, color: t.danger)),
          ]),
        );
    var coveredUntil = 0;
    for (final p in periods) {
      if (p.number <= coveredUntil) continue;
      final group = byStart[p.number];
      final start = toMinutes(p.start);
      if (!nowShown && nowMinutes < start) {
        items.add(nowLine());
        nowShown = true;
      }
      if (group == null) {
        items.add(Padding(
          padding: const EdgeInsets.only(bottom: Space.s2),
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s3),
            decoration: BoxDecoration(border: Border.all(color: t.border), color: t.bg),
            child: Text('${p.start} – ${p.end} · Pas de cours', style: TextStyle(color: t.textSecondary, fontSize: FontSizes.sm)),
          ),
        ));
        continue;
      }
      coveredUntil = group.map((s) => s.endPeriod).reduce((a, b) => a > b ? a : b);
      for (final s in group) {
        final a = toMinutes(s.start), b = toMinutes(s.end);
        final current = isToday && a <= nowMinutes && nowMinutes < b;
        final past = isToday && nowMinutes >= b;
        items.add(Padding(
          padding: const EdgeInsets.only(bottom: Space.s2),
          child: SessionCard(
            session: s,
            state: current ? SessionState.current : (past ? SessionState.past : null),
            progress: current ? (nowMinutes - a) / (b - a) : null,
          ),
        ));
      }
    }
    if (!nowShown && day.sessions.isNotEmpty && nowMinutes >= toMinutes(day.sessions.last.end)) items.add(nowLine());
    return Padding(padding: const EdgeInsets.symmetric(horizontal: Space.s4), child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: items));
  }

  static String _hhmm(int m) => '${(m ~/ 60).toString().padLeft(2, '0')}:${(m % 60).toString().padLeft(2, '0')}';
}

/// Messages quand l'emploi du temps n'est pas affichable (même textes que le web, au vouvoiement).
class TimetableStatusMessage extends StatelessWidget {
  const TimetableStatusMessage(this.data, {super.key, this.onGoToWeek});
  final MyTimetableResponse data;
  final ValueChanged<DateTime>? onGoToWeek;

  Widget _outOfPeriod(BuildContext context) {
    final info = data.timetable;
    final monday = data.week?.monday;
    final before = info != null && monday != null && monday.isBefore(info.firstWeek);
    final target = before ? info.firstWeek : info?.lastWeek;
    final f = DateFormat('d MMM', 'fr_FR');
    final valid = info?.validFrom != null && info?.validTo != null ? ' (emploi du temps valable du ${f.format(info!.validFrom!)} au ${f.format(info.validTo!)})' : '';
    return EmptyState(
      icon: Icons.beach_access_outlined,
      tone: context.tokens.coral,
      title: 'Pas de cours publié pour cette période',
      text: 'Examens ou vacances : rien sur EduPage pour cette semaine$valid.',
      action: target != null && onGoToWeek != null
          ? FilledButton(
              onPressed: () => onGoToWeek!(target),
              child: Text(before ? 'Aller à la première semaine (${f.format(target)})' : 'Aller à la dernière semaine (${f.format(target)})'))
          : null,
    );
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return switch (data.status) {
      MyTimetableStatus.notApplicable => EmptyState(
          icon: Icons.school_outlined,
          tone: t.violet,
          title: "L'emploi du temps enseignant arrive bientôt",
          text: "Pour l'instant, l'emploi du temps est disponible pour les classes d'étudiants."),
      MyTimetableStatus.noGroup => EmptyState(
          icon: Icons.group_add_outlined,
          tone: t.mint,
          title: 'Choisissez votre classe',
          text: "Votre emploi du temps s'affichera dès que votre classe sera enregistrée.",
          action: FilledButton(onPressed: () => context.push('/classe'), child: const Text('Choisir ma classe'))),
      MyTimetableStatus.notSynced => EmptyState(
          icon: data.syncInProgress ? Icons.sync : Icons.cloud_off_outlined,
          tone: data.syncInProgress ? t.sky : t.sun,
          title: data.syncInProgress
              ? 'Récupération de votre emploi du temps…'
              : (data.autoFetchStopped ? 'Emploi du temps indisponible' : 'EduPage ne répond pas pour le moment'),
          text: data.syncInProgress
              ? "Il arrive d'EduPage, l'écran se met à jour tout seul."
              : (data.autoFetchStopped
                  ? 'EduPage ne répond pas depuis plus de 24 heures. Il sera récupéré lors de la prochaine synchronisation de la faculté.'
                  : "Nouvel essai automatique : l'écran se mettra à jour dès que l'emploi du temps sera récupéré.")),
      MyTimetableStatus.noSessions => EmptyState(
          icon: Icons.event_note_outlined,
          tone: t.sky,
          title: 'Aucun cours trouvé',
          text: 'Aucun cours pour ${data.group?.fullName ?? 'votre classe'} dans l\'emploi du temps EduPage actuel'
              '${data.timetable != null ? ' (${data.timetable!.label})' : ''}.'),
      MyTimetableStatus.outOfPeriod => _outOfPeriod(context),
      _ => const EmptyState(icon: Icons.event_note_outlined, title: 'Emploi du temps indisponible'),
    };
  }
}
