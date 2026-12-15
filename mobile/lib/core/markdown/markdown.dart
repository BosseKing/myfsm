/// Markdown limité des publications, identique au web (`web/src/announcements/markdown.ts`) : **gras**,
/// listes (« - » ou « 1. »), liens [texte](https://…) et adresses http(s) nues. Tout le reste est du texte ;
/// seuls les liens http(s) sont acceptés (jamais « javascript: »).
library;

sealed class Inline {
  const Inline();
}

final class TextInline extends Inline {
  TextInline(this.text);
  String text;
}

final class BoldInline extends Inline {
  const BoldInline(this.children);
  final List<Inline> children;
}

final class LinkInline extends Inline {
  const LinkInline(this.href, this.text);
  final String href;
  final String text;
}

sealed class Block {
  const Block();
}

final class ParagraphBlock extends Block {
  const ParagraphBlock(this.lines);
  final List<List<Inline>> lines;
}

final class ListBlock extends Block {
  const ListBlock({required this.ordered, required this.items});
  final bool ordered;
  final List<List<Inline>> items;
}

final _bullet = RegExp(r'^\s*[-*•]\s+(.*)$');
final _numbered = RegExp(r'^\s*\d{1,3}[.)]\s+(.*)$');

List<Block> parseBlocks(String source) {
  final blocks = <Block>[];
  var paragraph = <List<Inline>>[];
  bool? listOrdered;
  var listItems = <List<Inline>>[];

  void flushParagraph() {
    if (paragraph.isNotEmpty) blocks.add(ParagraphBlock(paragraph));
    paragraph = [];
  }

  void flushList() {
    if (listOrdered != null) blocks.add(ListBlock(ordered: listOrdered!, items: listItems));
    listOrdered = null;
    listItems = [];
  }

  for (final raw in source.replaceAll(RegExp(r'\r\n?'), '\n').split('\n')) {
    final line = raw.trimRight();
    final bullet = _bullet.firstMatch(line);
    final numbered = bullet == null ? _numbered.firstMatch(line) : null;
    if (bullet != null || numbered != null) {
      flushParagraph();
      final ordered = numbered != null;
      if (listOrdered != null && listOrdered != ordered) flushList();
      listOrdered ??= ordered;
      listItems.add(parseInline((bullet ?? numbered)!.group(1) ?? ''));
    } else if (line.trim().isEmpty) {
      flushParagraph();
      flushList();
    } else {
      flushList();
      paragraph.add(parseInline(line.trim()));
    }
  }
  flushParagraph();
  flushList();
  return blocks;
}

/// Seules les adresses http(s) sont des liens.
String? safeHref(String href) {
  final uri = Uri.tryParse(href.trim());
  if (uri == null || !uri.hasAuthority || (uri.scheme != 'http' && uri.scheme != 'https')) return null;
  return uri.toString();
}

final _token = RegExp(r'''\*\*(.+?)\*\*|\[([^\]\n]+)\]\(([^)\s]+)\)|(https?://[^\s<>()]+[^\s<>().,;:!?'"»])''');

List<Inline> parseInline(String text) {
  final out = <Inline>[];
  void pushText(String t) {
    if (t.isEmpty) return;
    final prev = out.isEmpty ? null : out.last;
    if (prev is TextInline) {
      prev.text += t;
    } else {
      out.add(TextInline(t));
    }
  }

  var last = 0;
  for (final m in _token.allMatches(text)) {
    pushText(text.substring(last, m.start));
    final whole = m.group(0)!;
    final bold = m.group(1), label = m.group(2), href = m.group(3), bare = m.group(4);
    if (bold != null) {
      out.add(BoldInline(parseInline(bold)));
    } else if (label != null && href != null) {
      final safe = safeHref(href);
      safe != null ? out.add(LinkInline(safe, label)) : pushText(whole);
    } else if (bare != null) {
      final safe = safeHref(bare);
      safe != null ? out.add(LinkInline(safe, bare)) : pushText(whole);
    }
    last = m.end;
  }
  pushText(text.substring(last));
  return out;
}

/// Texte sans syntaxe (aperçus, lecteurs d'écran).
String plainText(String source) {
  String flat(List<Inline> nodes) => nodes
      .map((n) => switch (n) {
            TextInline(:final text) => text,
            LinkInline(:final text) => text,
            BoldInline(:final children) => flat(children),
          })
      .join();
  return parseBlocks(source)
      .map((b) => switch (b) {
            ParagraphBlock(:final lines) => lines.map(flat).join(' '),
            ListBlock(:final items) => items.map(flat).join(' '),
          })
      .join(' ');
}
