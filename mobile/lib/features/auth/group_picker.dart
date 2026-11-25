import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';

final groupTreeProvider = FutureProvider((ref) => guard(ref.read(apiProvider).groups.getGroupTree()));

const _other = '__other__';

/// Ordre et libellés des catégories de filières (comme le web).
const _categories = [
  (ProgramCategory.cyclePreparatoire, 'Cycle préparatoire'),
  (ProgramCategory.licence, 'Licences'),
  (ProgramCategory.mastereProfessionnel, 'Mastères professionnels'),
  (ProgramCategory.mastereRecherche, 'Mastères de recherche'),
  (ProgramCategory.autre, 'Autres'),
];

String _tdKey(GroupTreeTd td) => '${td.td ?? ''}|${td.section ?? ''}';

String _tdLabel(GroupTreeTd td) {
  final s = td.section;
  final section = s == null ? null : (s.length == 1 ? 'section $s' : 'parcours $s');
  if (td.td != null) return section != null ? 'TD ${td.td} ($section)' : 'TD ${td.td}';
  return section != null ? section[0].toUpperCase() + section.substring(1) : 'Classe unique';
}

String _tpLabel(GroupTreeTp tp) => tp.tp != null ? 'TP ${tp.tp}' : 'Classe entière';

/// Choix de la classe en cascade : filière → niveau → TD / section → TP (un seul choix possible : d'office).
class GroupPicker extends ConsumerStatefulWidget {
  const GroupPicker({super.key, required this.onChanged, this.error});
  final ValueChanged<({String id, String name})?> onChanged;
  final String? error;

  @override
  ConsumerState<GroupPicker> createState() => _GroupPickerState();
}

class _GroupPickerState extends ConsumerState<GroupPicker> {
  String? _program, _level, _td, _group;
  ({String id, String name})? _last;

  void _emit(({String id, String name})? value) {
    if (value?.id == _last?.id) return;
    _last = value;
    WidgetsBinding.instance.addPostFrameCallback((_) => widget.onChanged(value));
  }

  @override
  Widget build(BuildContext context) {
    final tree = ref.watch(groupTreeProvider);
    return tree.when(
      loading: () => const Padding(padding: EdgeInsets.symmetric(vertical: Space.s3), child: LinearProgressIndicator()),
      error: (e, _) => ErrorBox(e, onRetry: () => ref.invalidate(groupTreeProvider)),
      data: (data) {
        if (data.programs.isEmpty && data.unclassified.isEmpty) {
          return Text('Aucune classe disponible pour le moment. Réessayez plus tard.', style: Theme.of(context).textTheme.bodySmall);
        }
        final program = data.programs.where((p) => p.program == _program).firstOrNull;
        final levels = program?.levels ?? const <GroupTreeLevel>[];
        final level = levels.length == 1 ? levels.first : levels.where((l) => '${l.level}' == _level).firstOrNull;
        final tds = level?.tds ?? const <GroupTreeTd>[];
        final td = tds.length == 1 ? tds.first : tds.where((t) => _tdKey(t) == _td).firstOrNull;
        final tps = td?.tps ?? const <GroupTreeTp>[];

        ({String id, String name})? resolved;
        if (_program == _other) {
          final g = data.unclassified.where((g) => g.groupId == _group).firstOrNull;
          if (g != null) resolved = (id: g.groupId, name: g.displayName ?? g.fullName);
        } else {
          final tp = tps.length == 1 ? tps.first : tps.where((t) => t.groupId == _group).firstOrNull;
          if (tp != null) resolved = (id: tp.groupId, name: tp.fullName);
        }
        _emit(resolved);

        final programItems = <(String, String)>[
          for (final (category, _) in _categories)
            for (final p in data.programs.where((p) => p.category == category)) (p.program, p.name != p.program ? '${p.name} (${p.program})' : p.program),
          if (data.unclassified.isNotEmpty) (_other, 'Autre classe'),
        ];
        final t = context.tokens;
        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            AppSelect<String>(
              label: 'Filière',
              value: _program,
              items: programItems,
              onChanged: (v) => setState(() { _program = v; _level = null; _td = null; _group = null; }),
            ),
            if (_program == _other) ...[
              const SizedBox(height: Space.s3),
              AppSelect<String>(
                label: 'Classe',
                value: _group,
                items: [for (final g in data.unclassified) (g.groupId, g.displayName ?? g.fullName)],
                onChanged: (v) => setState(() => _group = v),
              ),
            ],
            if (program != null && levels.length > 1) ...[
              const SizedBox(height: Space.s3),
              AppSelect<String>(
                label: 'Niveau',
                value: _level,
                items: [for (final l in levels) ('${l.level}', '${l.level}${l.level == 1 ? 're' : 'e'} année')],
                onChanged: (v) => setState(() { _level = v; _td = null; _group = null; }),
              ),
            ],
            if (level != null && tds.length > 1) ...[
              const SizedBox(height: Space.s3),
              AppSelect<String>(
                label: 'TD / section',
                value: _td,
                items: [for (final x in tds) (_tdKey(x), _tdLabel(x))],
                onChanged: (v) => setState(() { _td = v; _group = null; }),
              ),
            ],
            if (td != null && tps.length > 1) ...[
              const SizedBox(height: Space.s3),
              AppSelect<String>(
                label: 'TP',
                value: _group,
                items: [for (final tp in tps) (tp.groupId, _tpLabel(tp))],
                onChanged: (v) => setState(() => _group = v),
              ),
            ],
            if (resolved != null) ...[
              const SizedBox(height: Space.s3),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s3),
                decoration: BoxDecoration(color: t.mintSoft, borderRadius: BorderRadius.circular(Radii.md)),
                child: Text(resolved.name, style: TextStyle(color: t.mintInk, fontWeight: FontWeight.w700)),
              ),
            ],
            if (widget.error != null) ...[
              const SizedBox(height: Space.s2),
              Text(widget.error!, style: TextStyle(color: t.danger, fontSize: FontSizes.sm, fontWeight: FontWeight.w500)),
            ],
          ],
        );
      },
    );
  }
}
