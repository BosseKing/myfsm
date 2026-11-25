import { useEffect, useId, useRef, useState, type KeyboardEvent } from "react";
import { parseBlocks, safeHref, type Inline } from "../announcements/markdown";
import { Icon } from "./Icon";
import "./richtext.css";

/*
 * Éditeur de texte mis en forme : gras, listes et liens s'affichent directement pendant la saisie, sans
 * symbole à taper. Le texte reste stocké dans le Markdown limité des publications (**gras**, « - », « 1. »,
 * [texte](https://…)) : le serveur et l'affichage ne changent pas. Rien n'est jamais injecté en HTML :
 * le contenu initial est construit nœud par nœud, et un texte collé arrive en texte brut.
 */

type Props = {
  value: string;
  onChange: (markdown: string) => void;
  label: string;
  placeholder?: string;
  maxLength?: number;
  autoFocus?: boolean;
  /** Hauteur minimale en lignes. */
  rows?: number;
};

export function RichTextEditor({ value, onChange, label, placeholder, maxLength = 5000, autoFocus, rows = 4 }: Props) {
  const ref = useRef<HTMLDivElement>(null);
  const emitted = useRef<string | null>(null);
  const saved = useRef<Range | null>(null);
  const [active, setActive] = useState({ bold: false, ul: false, ol: false });
  const [linkOpen, setLinkOpen] = useState(false);
  const [linkUrl, setLinkUrl] = useState("");
  const [empty, setEmpty] = useState(!value.trim());
  const id = useId();

  // Contenu initial, ou valeur changée de l'extérieur (ex. formulaire vidé après publication).
  useEffect(() => {
    const el = ref.current;
    if (!el || value === emitted.current) return;
    el.replaceChildren(...toNodes(value));
    emitted.current = value;
    setEmpty(!value.trim());
  }, [value]);

  useEffect(() => {
    if (autoFocus) ref.current?.focus();
  }, [autoFocus]);

  // États des boutons (gras, listes) selon la position du curseur.
  useEffect(() => {
    const update = () => {
      if (!ref.current?.contains(document.getSelection()?.anchorNode ?? null)) return;
      setActive({
        bold: document.queryCommandState("bold"),
        ul: document.queryCommandState("insertUnorderedList"),
        ol: document.queryCommandState("insertOrderedList"),
      });
    };
    document.addEventListener("selectionchange", update);
    return () => document.removeEventListener("selectionchange", update);
  }, []);

  const sync = () => {
    const el = ref.current;
    if (!el) return;
    const md = toMarkdown(el);
    emitted.current = md;
    setEmpty(!el.textContent?.trim() && !el.querySelector("li"));
    onChange(md);
  };

  const run = (command: string, arg?: string) => {
    ref.current?.focus();
    document.execCommand(command, false, arg);
    sync();
  };

  const saveSelection = () => {
    const sel = document.getSelection();
    saved.current = sel && sel.rangeCount && ref.current?.contains(sel.anchorNode) ? sel.getRangeAt(0).cloneRange() : null;
  };

  const addLink = () => {
    const href = safeHref(/^https?:\/\//i.test(linkUrl.trim()) ? linkUrl : `https://${linkUrl.trim()}`);
    if (!href) return;
    ref.current?.focus();
    const sel = document.getSelection();
    if (saved.current && sel) { sel.removeAllRanges(); sel.addRange(saved.current); }
    if (!sel || !sel.rangeCount || sel.isCollapsed) {
      // Pas de texte sélectionné : on insère l'adresse elle-même comme lien.
      const a = document.createElement("a");
      a.href = href;
      a.textContent = href;
      const range = sel?.rangeCount ? sel.getRangeAt(0) : null;
      if (range && ref.current?.contains(range.startContainer)) { range.insertNode(a); range.setStartAfter(a); range.collapse(true); }
      else ref.current?.append(a);
    } else {
      document.execCommand("createLink", false, href);
    }
    setLinkOpen(false);
    setLinkUrl("");
    sync();
  };

  const onKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
      e.preventDefault();
      saveSelection();
      setLinkOpen(true);
    }
  };

  const length = value.length;
  // Les boutons gardent la sélection du texte (mousedown sans prendre le focus).
  const keep = (e: React.MouseEvent) => e.preventDefault();

  return (
    <div className="rte">
      <div className="rte-tools" role="toolbar" aria-label="Mise en forme" aria-controls={id}>
        <button type="button" onMouseDown={keep} onClick={() => run("bold")} aria-pressed={active.bold} title="Gras (Ctrl+B)">
          <Icon name="bold" size={18} /><span className="sr-only">Gras</span>
        </button>
        <button type="button" onMouseDown={keep} onClick={() => run("insertUnorderedList")} aria-pressed={active.ul} title="Liste à puces">
          <Icon name="list" size={18} /><span className="sr-only">Liste à puces</span>
        </button>
        <button type="button" onMouseDown={keep} onClick={() => run("insertOrderedList")} aria-pressed={active.ol} title="Liste numérotée">
          <Icon name="listOrdered" size={18} /><span className="sr-only">Liste numérotée</span>
        </button>
        <button type="button" onMouseDown={keep} onClick={() => { saveSelection(); setLinkOpen((o) => !o); }} aria-pressed={linkOpen} title="Lien (Ctrl+K)">
          <Icon name="link" size={18} /><span className="sr-only">Lien</span>
        </button>
        {length > maxLength * 0.8 && (
          <span className={`rte-count${length > maxLength ? " over" : ""}`}>{length} / {maxLength}</span>
        )}
      </div>
      {linkOpen && (
        <div className="rte-link">
          <input type="url" inputMode="url" placeholder="Adresse du lien (https://…)" aria-label="Adresse du lien" value={linkUrl} autoFocus
            onChange={(e) => setLinkUrl(e.target.value)}
            onKeyDown={(e) => { if (e.key === "Enter") { e.preventDefault(); addLink(); } if (e.key === "Escape") setLinkOpen(false); }} />
          <button type="button" className="btn btn-small" onClick={addLink} disabled={!linkUrl.trim()}>Ajouter</button>
        </div>
      )}
      <div
        id={id}
        ref={ref}
        className="rte-area"
        contentEditable
        role="textbox"
        aria-multiline
        aria-label={label}
        data-empty={empty || undefined}
        data-placeholder={placeholder}
        style={{ minHeight: `calc(${rows} * 1.6em + 2 * var(--space-3))` }}
        onInput={sync}
        onKeyDown={onKeyDown}
        onPaste={(e) => { e.preventDefault(); document.execCommand("insertText", false, e.clipboardData.getData("text/plain")); }}
        onDrop={(e) => e.preventDefault()}
        suppressContentEditableWarning
      />
    </div>
  );
}

/* ---------- Markdown → nœuds (affichage dans l'éditeur, sans HTML injecté) ---------- */

function inlineNodes(nodes: Inline[]): Node[] {
  return nodes.map((n) => {
    if (n.kind === "text") return document.createTextNode(n.text);
    if (n.kind === "bold") {
      const b = document.createElement("b");
      b.append(...inlineNodes(n.children));
      return b;
    }
    const a = document.createElement("a");
    a.href = n.href;
    a.textContent = n.text;
    return a;
  });
}

function toNodes(markdown: string): Node[] {
  const out: Node[] = [];
  const line = (content: Node[]) => {
    const div = document.createElement("div");
    if (content.length) div.append(...content);
    else div.append(document.createElement("br"));
    return div;
  };
  parseBlocks(markdown).forEach((block, i) => {
    if (i > 0 && block.kind === "paragraph") out.push(line([])); // ligne vide entre deux paragraphes
    if (block.kind === "paragraph") block.lines.forEach((l) => out.push(line(inlineNodes(l))));
    else {
      const list = document.createElement(block.ordered ? "ol" : "ul");
      for (const item of block.items) {
        const li = document.createElement("li");
        li.append(...inlineNodes(item));
        list.append(li);
      }
      out.push(list);
    }
  });
  return out;
}

/* ---------- Nœuds → Markdown (enregistrement) ---------- */

const BLOCKS = new Set(["DIV", "P", "H1", "H2", "H3", "H4", "BLOCKQUOTE", "PRE"]);

function isBold(el: HTMLElement) {
  if (el.tagName === "B" || el.tagName === "STRONG") return true;
  const w = el.style.fontWeight;
  return w === "bold" || Number(w) >= 600;
}

function inlineMarkdown(node: Node): string {
  if (node.nodeType === Node.TEXT_NODE) return (node.textContent ?? "").replace(/ /g, " ");
  if (!(node instanceof HTMLElement)) return "";
  if (node.tagName === "BR") return "\n";
  const inner = [...node.childNodes].map(inlineMarkdown).join("");
  if (node.tagName === "A") {
    const href = safeHref(node.getAttribute("href") ?? "");
    const text = inner.trim();
    return href ? (text && text !== href ? `[${text}](${href})` : href) : inner;
  }
  if (isBold(node)) {
    // Espaces hors des marqueurs : « **mot** » et non « ** mot **».
    const m = /^(\s*)([\s\S]*?)(\s*)$/.exec(inner);
    return m && m[2] ? `${m[1]}**${m[2]}**${m[3]}` : inner;
  }
  return inner;
}

function toMarkdown(root: HTMLElement): string {
  const lines: string[] = [];
  let current = "";
  const flush = () => { lines.push(current); current = ""; };

  const walk = (node: Node) => {
    if (node instanceof HTMLElement && (node.tagName === "UL" || node.tagName === "OL")) {
      if (current) flush();
      let n = 1;
      for (const li of node.children) {
        if (li.tagName !== "LI") continue;
        const text = inlineMarkdown(li).replace(/\n+/g, " ").trim();
        lines.push(node.tagName === "OL" ? `${n++}. ${text}` : `- ${text}`);
      }
      return;
    }
    if (node instanceof HTMLElement && BLOCKS.has(node.tagName)) {
      if (current) flush();
      const before = lines.length;
      for (const child of node.childNodes) walk(child);
      if (current || lines.length === before) flush(); // ligne vide conservée (séparation de paragraphes)
      return;
    }
    if (node instanceof HTMLElement && node.tagName === "BR") { flush(); return; }
    current += inlineMarkdown(node);
  };

  for (const child of root.childNodes) walk(child);
  if (current) flush();
  return lines.map((l) => l.replace(/[ \t]+$/g, "")).join("\n").replace(/\n{3,}/g, "\n\n").trim();
}

export const __test = { toMarkdown, toNodes };
