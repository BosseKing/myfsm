import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import '../timetable/session_card.dart';
import '../timetable/timetable_repository.dart';
import '../timetable/week_page.dart' show TimetableStatusMessage;

/// Premier cours après le jour [after] dans les données (même semaine).
({DateTime date, TimetableSessionDto session})? _firstAfter(MyTimetableResponse? data, DateTime after) {
  if (data == null || data.status != MyTimetableStatus.available) return null;
  for (final d in data.days) {
    if (d.date.isAfter(after) && d.sessions.isNotEmpty) return (date: d.date, session: d.sessions.first);
  }
  return null;
}

/// « Aujourd'hui » : date, semaine A / B et cours du moment (en cours avec progression, prochain, ou repos).
class TodayCard extends ConsumerWidget {
  const TodayCard({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = context.tokens;
    final now = nowInTunis();
    final week = ref.watch(timetableProvider(null));
    final data = week.value?.data;
    final available = data?.status == MyTimetableStatus.available;
    final today = data?.week?.today ?? now.date;
    final day = data?.days.where((d) => sameDay(d.date, today)).firstOrNull;
    final sessions = day?.sessions ?? const <TimetableSessionDto>[];
    final current = sessions.where((s) => toMinutes(s.start) <= now.minutes && now.minutes < toMinutes(s.end)).firstOrNull;
    final next = sessions.where((s) => toMinutes(s.start) > now.minutes).firstOrNull;
    final laterThisWeek = available ? _firstAfter(data, today) : null;
    final needNextWeek = available && current == null && next == null && laterThisWeek == null && data?.week != null;
    final nextWeek = needNextWeek ? ref.watch(timetableProvider(weekParam(data!.week!.monday.add(const Duration(days: 7))))).value?.data : null;
    final upcoming = current == null && next == null ? (laterThisWeek ?? _firstAfter(nextWeek, today)) : null;

    return Container(
      color: t.surface,
      padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s3),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(children: [
            Expanded(child: Text(formatLongDay(today), style: Theme.of(context).textTheme.titleMedium)),
            if (available && data?.week != null)
              Container(
                padding: const EdgeInsets.symmetric(horizontal: Space.s3, vertical: 3),
                decoration: BoxDecoration(color: t.text, borderRadius: BorderRadius.circular(Radii.pill)),
                child: Text('Semaine ${data!.week!.parity.json}', style: TextStyle(color: t.bg, fontSize: 12, fontWeight: FontWeight.w700)),
              ),
          ]),
          const SizedBox(height: Space.s3),
          if (week.isLoading && data == null)
            const Skeleton(height: 132, radius: 0)
          else if (week.hasError && data == null)
            ErrorBox(week.error, onRetry: () => ref.invalidate(timetableProvider(null)))
          else if (data != null && !available)
            TimetableStatusMessage(data)
          else ...[
            _NowCard(current: current, next: next, upcoming: upcoming, now: now.minutes, inPeriod: day?.inPeriod ?? true),
            Align(
              alignment: Alignment.centerRight,
              child: TextButton.icon(
                onPressed: () => context.go('/emploi-du-temps'),
                iconAlignment: IconAlignment.end,
                icon: const Icon(Icons.arrow_forward, size: 16),
                label: Text(sessions.isNotEmpty ? 'Ma journée : ${sessions.length} séance${sessions.length > 1 ? 's' : ''}' : 'Toute la semaine'),
                style: TextButton.styleFrom(foregroundColor: t.textSecondary),
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _NowCard extends StatelessWidget {
  const _NowCard({required this.current, required this.next, required this.upcoming, required this.now, required this.inPeriod});
  final TimetableSessionDto? current, next;
  final ({DateTime date, TimetableSessionDto session})? upcoming;
  final int now;
  final bool inPeriod;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final onAccent = t.onAccent;
    final session = current ?? next;
    final label = TextStyle(color: onAccent.withValues(alpha: .9), fontWeight: FontWeight.w700, fontSize: FontSizes.sm);
    final title = TextStyle(fontFamily: Fonts.display, fontWeight: FontWeight.w700, fontSize: 26, height: 1.1, letterSpacing: -.5, color: onAccent);
    final meta = TextStyle(color: onAccent.withValues(alpha: .9), fontSize: FontSizes.base);

    List<Widget> body;
    if (session == null) {
      final u = upcoming;
      body = [
        Text(inPeriod ? "Plus de cours aujourd'hui" : "Pas de cours publié aujourd'hui", style: label),
        const SizedBox(height: Space.s2),
        if (u != null) ...[
          Text(u.session.subject, style: title),
          const SizedBox(height: Space.s1),
          Text(
            'Prochain cours · ${formatWeekday(u.date)} ${u.date.day} à ${u.session.start}${u.session.rooms.isNotEmpty ? ' · ${u.session.rooms.join(', ')}' : ''}',
            style: meta,
          ),
        ] else
          Text('Profitez de votre journée', style: title),
      ];
    } else {
      final start = toMinutes(session.start), end = toMinutes(session.end);
      final live = current != null;
      body = [
        Text(live ? 'En cours · fin dans ${formatDelay(end - now)}' : 'Prochain cours · dans ${formatDelay(start - now)}', style: label),
        const SizedBox(height: Space.s2),
        Text(session.subject, style: title),
        const SizedBox(height: Space.s1),
        Text(
          [
            '${session.start} – ${session.end}',
            if (session.rooms.isNotEmpty) session.rooms.join(', '),
            if (session.teachers.isNotEmpty) session.teachers.join(', '),
          ].join(' · '),
          style: meta,
        ),
        const SizedBox(height: Space.s3),
        Row(children: [
          Container(
            padding: const EdgeInsets.symmetric(horizontal: Space.s3, vertical: 3),
            decoration: BoxDecoration(color: onAccent.withValues(alpha: .18), borderRadius: BorderRadius.circular(Radii.pill)),
            child: Text(kindStyle(context, session.kind).label, style: TextStyle(color: onAccent, fontWeight: FontWeight.w700, fontSize: 12)),
          ),
          if (session.subgroup != null) ...[
            const SizedBox(width: Space.s2),
            Text(session.subgroup!, style: meta.copyWith(fontSize: 12)),
          ],
        ]),
        if (live) ...[
          const SizedBox(height: Space.s4),
          ClipRRect(
            borderRadius: BorderRadius.circular(Radii.pill),
            child: LinearProgressIndicator(
              value: ((now - start) / (end - start)).clamp(0, 1),
              minHeight: 6,
              color: t.sun,
              backgroundColor: onAccent.withValues(alpha: .22),
            ),
          ),
        ],
      ];
    }
    // Carte violette carrée, soleil jaune en haut à droite (comme le web).
    return ClipRect(
      child: Container(
        color: t.accent,
        child: Stack(children: [
          Positioned(right: -40, top: -40, child: Container(width: 140, height: 140, decoration: BoxDecoration(color: t.sun, shape: BoxShape.circle))),
          Padding(
            padding: const EdgeInsets.all(Space.s5),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: body),
          ),
        ]),
      ),
    );
  }
}
