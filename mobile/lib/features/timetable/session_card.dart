import 'package:flutter/material.dart';

import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';

/// Type de séance → couleur (règle fixe dans toute la plateforme) : Cours = violet, TD = corail, TP = menthe,
/// autre = bleu.
({Color base, Color soft, Color ink, String label}) kindStyle(BuildContext context, String? kind) {
  final t = context.tokens;
  return switch (kind) {
    'CR' => (base: t.violet, soft: t.violetSoft, ink: t.violetInk, label: 'Cours'),
    'TD' => (base: t.coral, soft: t.coralSoft, ink: t.coralInk, label: 'TD'),
    'TP' => (base: t.mint, soft: t.mintSoft, ink: t.mintInk, label: 'TP'),
    _ => (base: t.sky, soft: t.skySoft, ink: t.skyInk, label: kind ?? 'Séance'),
  };
}

class KindPill extends StatelessWidget {
  const KindPill(this.kind, {super.key});
  final String? kind;

  @override
  Widget build(BuildContext context) {
    final k = kindStyle(context, kind);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
      decoration: BoxDecoration(color: k.soft, borderRadius: BorderRadius.circular(Radii.pill)),
      child: Text(k.label, style: TextStyle(color: k.ink, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}

enum SessionState { past, current }

/// Carte d'une séance : matière, salle, enseignant ; seule la pastille du type est en couleur. En cours :
/// contour d'accent et progression ; passée : texte atténué (jamais transparente).
class SessionCard extends StatelessWidget {
  const SessionCard({super.key, required this.session, this.state, this.progress});
  final TimetableSessionDto session;
  final SessionState? state;
  final double? progress;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final k = kindStyle(context, session.kind);
    final past = state == SessionState.past;
    final muted = past ? t.textSecondary : t.text;
    final tags = [
      if (session.subgroup != null) session.subgroup!,
      if (session.weeks != WeekPattern.all) 'Semaine ${session.weeks.json}',
      if (session.sharedWithClasses > 1) 'Commun à ${session.sharedWithClasses} classes',
    ];
    return Container(
      decoration: BoxDecoration(
        color: t.surface,
        border: Border(
          left: BorderSide(color: k.base, width: 4),
          top: BorderSide(color: state == SessionState.current ? t.accent : t.border),
          right: BorderSide(color: state == SessionState.current ? t.accent : t.border),
          bottom: BorderSide(color: state == SessionState.current ? t.accent : t.border),
        ),
      ),
      padding: const EdgeInsets.fromLTRB(Space.s4, Space.s3, Space.s4, Space.s3),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(child: Text(session.subject, style: TextStyle(fontWeight: FontWeight.w700, fontSize: FontSizes.base, color: muted))),
              const SizedBox(width: Space.s2),
              KindPill(session.kind),
            ],
          ),
          const SizedBox(height: Space.s1),
          Text('${session.start} – ${session.end}', style: TextStyle(color: t.textSecondary, fontFeatures: const [FontFeature.tabularFigures()])),
          const SizedBox(height: 2),
          Wrap(
            spacing: Space.s3,
            runSpacing: 2,
            children: [
              _Meta(Icons.place_outlined, session.rooms.isEmpty ? 'Salle non indiquée' : session.rooms.join(', ')),
              if (session.teachers.isNotEmpty) _Meta(Icons.person_outline, session.teachers.join(', ')),
            ],
          ),
          if (tags.isNotEmpty) ...[
            const SizedBox(height: Space.s2),
            Wrap(spacing: Space.s1, runSpacing: Space.s1, children: [
              for (final tag in tags)
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: Space.s2, vertical: 2),
                  decoration: BoxDecoration(color: t.bgSubtle, borderRadius: BorderRadius.circular(Radii.pill)),
                  child: Text(tag, style: TextStyle(fontSize: 12, color: t.textSecondary, fontWeight: FontWeight.w600)),
                ),
            ]),
          ],
          if (progress != null) ...[
            const SizedBox(height: Space.s3),
            ClipRRect(
              borderRadius: BorderRadius.circular(Radii.pill),
              child: LinearProgressIndicator(value: progress, minHeight: 4, color: t.accent, backgroundColor: t.bgSubtle),
            ),
          ],
        ],
      ),
    );
  }
}

class _Meta extends StatelessWidget {
  const _Meta(this.icon, this.text);
  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Row(mainAxisSize: MainAxisSize.min, children: [
      Icon(icon, size: 15, color: t.textSecondary),
      const SizedBox(width: 3),
      Flexible(child: Text(text, style: TextStyle(color: t.textSecondary, fontSize: FontSizes.sm))),
    ]);
  }
}
