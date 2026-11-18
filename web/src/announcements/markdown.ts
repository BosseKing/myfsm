/**
 * Markdown limité des annonces : **gras**, listes (« - » ou « 1. »), liens [texte](https://…) et adresses
 * http(s) nues. Tout le reste est du texte : aucun HTML n'est interprété (le rendu passe par React, jamais
 * par innerHTML), et seuls les liens http(s) sont acceptés (pas de « javascript: »).
 */

export type Inline =
  | { kind: "text"; text: string }
  | { kind: "bold"; children: Inline[] }
  | { kind: "link"; href: string; text: string };

export type Block =
  | { kind: "paragraph"; lines: Inline[][] }
  | { kind: "list"; ordered: boolean; items: Inline[][] };

const BULLET = /^\s*[-*•]\s+(.*)$/;
const NUMBERED = /^\s*\d{1,3}[.)]\s+(.*)$/;

export function parseBlocks(source: string): Block[] {
  const blocks: Block[] = [];
  let paragraph: Inline[][] = [];
  let list: { ordered: boolean; items: Inline[][] } | null = null;

  const flushParagraph = () => {
    if (paragraph.length) blocks.push({ kind: "paragraph", lines: paragraph });
    paragraph = [];
  };
  const flushList = () => {
    if (list) blocks.push({ kind: "list", ...list });
    list = null;
  };

  for (const raw of source.replace(/\r\n?/g, "\n").split("\n")) {
    const line = raw.trimEnd();
    const bullet = BULLET.exec(line);
    const numbered = bullet ? null : NUMBERED.exec(line);
    if (bullet || numbered) {
      flushParagraph();
      const ordered = !!numbered;
      if (list && list.ordered !== ordered) flushList();
      list ??= { ordered, items: [] };
      list.items.push(parseInline((bullet ?? numbered)![1] ?? ""));
    } else if (line.trim() === "") {
      flushParagraph();
      flushList();
    } else {
      flushList();
      paragraph.push(parseInline(line.trim()));
    }
  }
  flushParagraph();
  flushList();
  return blocks;
}

/** Seules les adresses http(s) sont des liens. */
export function safeHref(href: string): string | null {
  try {
    const url = new URL(href.trim());
    return url.protocol === "http:" || url.protocol === "https:" ? url.href : null;
  } catch {
    return null;
  }
}

const TOKEN = /\*\*(.+?)\*\*|\[([^\]\n]+)\]\(([^)\s]+)\)|(https?:\/\/[^\s<>()]+[^\s<>().,;:!?'"»])/g;

export function parseInline(text: string): Inline[] {
  const out: Inline[] = [];
  let last = 0;
  const pushText = (t: string) => {
    if (!t) return;
    const prev = out[out.length - 1];
    if (prev?.kind === "text") prev.text += t;
    else out.push({ kind: "text", text: t });
  };

  for (const match of text.matchAll(TOKEN)) {
    const index = match.index ?? 0;
    pushText(text.slice(last, index));
    const [whole, bold, label, href, bare] = match;
    if (bold !== undefined) {
      out.push({ kind: "bold", children: parseInline(bold) });
    } else if (label !== undefined && href !== undefined) {
      const safe = safeHref(href);
      if (safe) out.push({ kind: "link", href: safe, text: label });
      else pushText(whole);
    } else if (bare !== undefined) {
      const safe = safeHref(bare);
      if (safe) out.push({ kind: "link", href: safe, text: bare });
      else pushText(whole);
    }
    last = index + whole.length;
  }
  pushText(text.slice(last));
  return out;
}

/** Texte sans syntaxe (aperçus, lecteurs d'écran). */
export function plainText(source: string): string {
  const flat = (nodes: Inline[]): string => nodes.map((n) => (n.kind === "text" ? n.text : n.kind === "link" ? n.text : flat(n.children))).join("");
  return parseBlocks(source)
    .map((b) => (b.kind === "paragraph" ? b.lines.map(flat).join(" ") : b.items.map(flat).join(" ")))
    .join(" ");
}
