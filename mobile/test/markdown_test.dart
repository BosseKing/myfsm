import 'package:flutter_test/flutter_test.dart';
import 'package:myfsm/core/markdown/markdown.dart';

/// Markdown limité des publications : mêmes règles que le web (web/src/announcements/markdown.ts).
void main() {
  test('gras, liens et adresses nues', () {
    final nodes = parseInline('Rendez-vous **salle A-6** : [le plan](https://fsm.rnu.tn/plan) ou https://exemple.tn.');
    expect(nodes[0], isA<TextInline>().having((n) => n.text, 'text', 'Rendez-vous '));
    expect(nodes[1], isA<BoldInline>());
    expect(nodes[3], isA<LinkInline>().having((n) => n.href, 'href', 'https://fsm.rnu.tn/plan').having((n) => n.text, 'text', 'le plan'));
    expect(nodes[5], isA<LinkInline>().having((n) => n.href, 'href', 'https://exemple.tn'));
    expect((nodes.last as TextInline).text, '.'); // ponctuation finale hors du lien
  });

  test('liens dangereux : affichés comme du texte, jamais comme des liens', () {
    final nodes = parseInline('[clic](javascript:alert(1)) et [x](ftp://a.b)');
    expect(nodes.whereType<LinkInline>(), isEmpty);
    expect(safeHref('javascript:alert(1)'), isNull);
    expect(safeHref('https://fsm.rnu.tn'), 'https://fsm.rnu.tn');
  });

  test('paragraphes, listes à puces et numérotées', () {
    final blocks = parseBlocks('Bonjour,\nà tous\n\n- Analyse 1\n- Algèbre 1\n1. Premier\n2. Second\nFin');
    expect(blocks, hasLength(4));
    expect((blocks[0] as ParagraphBlock).lines, hasLength(2));
    expect(blocks[1], isA<ListBlock>().having((b) => b.ordered, 'ordered', false).having((b) => b.items.length, 'items', 2));
    expect(blocks[2], isA<ListBlock>().having((b) => b.ordered, 'ordered', true));
    expect(blocks[3], isA<ParagraphBlock>());
  });

  test('texte sans syntaxe (aperçus)', () {
    expect(plainText('**Révisions** : [ici](https://a.tn)\n- un\n- deux'), 'Révisions : ici un deux');
  });
}
