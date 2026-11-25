import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

import '../markdown/markdown.dart';
import '../theme/tokens.dart';

/// Rendu du Markdown limité (gras, listes, liens http(s)) : uniquement des widgets, jamais de HTML.
class MarkdownView extends StatefulWidget {
  const MarkdownView(this.source, {super.key, this.maxLines});
  final String source;
  final int? maxLines;

  @override
  State<MarkdownView> createState() => _MarkdownViewState();
}

class _MarkdownViewState extends State<MarkdownView> {
  final _recognizers = <TapGestureRecognizer>[];

  @override
  void dispose() {
    for (final r in _recognizers) {
      r.dispose();
    }
    super.dispose();
  }

  List<InlineSpan> _spans(List<Inline> nodes, TextStyle base) {
    final t = context.tokens;
    return [
      for (final n in nodes)
        switch (n) {
          TextInline(:final text) => TextSpan(text: text),
          BoldInline(:final children) => TextSpan(style: const TextStyle(fontWeight: FontWeight.w700), children: _spans(children, base)),
          LinkInline(:final href, :final text) => TextSpan(
              text: text,
              style: TextStyle(color: t.accent, decoration: TextDecoration.underline, decorationColor: t.accent),
              recognizer: (TapGestureRecognizer()..onTap = () => launchUrl(Uri.parse(href), mode: LaunchMode.externalApplication))
                ..also(_recognizers.add),
            ),
        },
    ];
  }

  @override
  Widget build(BuildContext context) {
    for (final r in _recognizers) {
      r.dispose();
    }
    _recognizers.clear();
    final base = Theme.of(context).textTheme.bodyMedium!;
    final blocks = parseBlocks(widget.source);
    final children = <Widget>[];
    for (final b in blocks) {
      switch (b) {
        case ParagraphBlock(:final lines):
          final spans = <InlineSpan>[];
          for (var i = 0; i < lines.length; i++) {
            if (i > 0) spans.add(const TextSpan(text: '\n'));
            spans.addAll(_spans(lines[i], base));
          }
          children.add(Text.rich(TextSpan(style: base, children: spans), maxLines: widget.maxLines, overflow: widget.maxLines == null ? null : TextOverflow.ellipsis));
        case ListBlock(:final ordered, :final items):
          children.add(Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (var i = 0; i < items.length; i++)
                Padding(
                  padding: const EdgeInsets.only(bottom: 2),
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      SizedBox(width: 22, child: Text(ordered ? '${i + 1}.' : '•', style: base)),
                      Expanded(child: Text.rich(TextSpan(style: base, children: _spans(items[i], base)))),
                    ],
                  ),
                ),
            ],
          ));
      }
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        for (var i = 0; i < children.length; i++) ...[if (i > 0) const SizedBox(height: Space.s2), children[i]],
      ],
    );
  }
}

extension _Also<T> on T {
  T also(void Function(T) f) {
    f(this);
    return this;
  }
}
