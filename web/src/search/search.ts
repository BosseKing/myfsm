import { useEffect, useState } from "react";
import type { Schemas } from "../api/client";
import type { IconName } from "../components/Icon";

export type SearchType = Schemas["SearchType"];
export type SearchHit = Schemas["SearchHit"];
export type SearchResponse = Schemas["SearchResponse"];

export const MIN_LENGTH = 2;
export const PEOPLE_MIN_LENGTH = 3;

/** Ordre et libellés des types (pastilles de la page de résultats, titres des groupes). */
export const SEARCH_TYPES: [SearchType, string, IconName][] = [
  ["Personnes", "Personnes", "users"],
  ["Communautes", "Clubs et groupes", "ribbon"],
  ["Ressources", "Ressources", "book"],
  ["Annonces", "Annonces", "feed"],
  ["Publications", "Publications", "chat"],
  ["Salles", "Salles", "door"],
];
export const typeLabel = (t: SearchType) => SEARCH_TYPES.find(([k]) => k === t)?.[1] ?? t;
export const typeIcon = (t: SearchType) => SEARCH_TYPES.find(([k]) => k === t)?.[2] ?? "search";

export const resultsPath = (q: string, type?: SearchType | null) =>
  `/recherche?q=${encodeURIComponent(q.trim())}${type ? `&type=${type}` : ""}`;

/** Texte saisi, retardé de 250 ms (suggestions pendant la frappe). */
export function useDebounced<T>(value: T, delay = 250) {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(value), delay);
    return () => window.clearTimeout(timer);
  }, [value, delay]);
  return debounced;
}

// ======================= Recherches récentes (sur l'appareil uniquement) =======================

const RECENT_PREFIX = "myfsm-recent-search:";
const RECENT_MAX = 8;
const recentKey = (userId: string) => RECENT_PREFIX + userId;
const listeners = new Set<() => void>();

export function readRecent(userId: string): string[] {
  try {
    const raw = localStorage.getItem(recentKey(userId));
    const list = raw ? (JSON.parse(raw) as unknown) : [];
    return Array.isArray(list) ? list.filter((x): x is string => typeof x === "string").slice(0, RECENT_MAX) : [];
  } catch {
    return [];
  }
}

function writeRecent(userId: string, list: string[]) {
  try {
    if (list.length === 0) localStorage.removeItem(recentKey(userId));
    else localStorage.setItem(recentKey(userId), JSON.stringify(list.slice(0, RECENT_MAX)));
  } catch { /* navigation privée */ }
  listeners.forEach((l) => l());
}

export function addRecent(userId: string, q: string) {
  const text = q.trim().replace(/\s+/g, " ");
  if (text.length < MIN_LENGTH) return;
  writeRecent(userId, [text, ...readRecent(userId).filter((x) => x.toLowerCase() !== text.toLowerCase())]);
}

export const removeRecent = (userId: string, q: string) => writeRecent(userId, readRecent(userId).filter((x) => x !== q));
export const clearRecent = (userId: string) => writeRecent(userId, []);

/** À la déconnexion : toutes les recherches récentes de l'appareil sont effacées. */
export function clearAllRecent() {
  try {
    for (let i = localStorage.length - 1; i >= 0; i--) {
      const key = localStorage.key(i);
      if (key?.startsWith(RECENT_PREFIX)) localStorage.removeItem(key);
    }
  } catch { /* navigation privée */ }
  listeners.forEach((l) => l());
}

export function useRecent(userId: string) {
  const [list, setList] = useState(() => readRecent(userId));
  useEffect(() => {
    const update = () => setList(readRecent(userId));
    listeners.add(update);
    update();
    return () => { listeners.delete(update); };
  }, [userId]);
  return list;
}

// ======================= Mise en évidence du terme =======================

const fold = (s: string) => s.normalize("NFD").replace(/\p{Mn}/gu, "").toLowerCase();

/** Découpe le texte en morceaux, ceux qui correspondent à un mot recherché (sans accents ni casse) marqués. */
export function highlight(text: string, q: string): { text: string; match: boolean }[] {
  const words = fold(q).split(/\s+/).filter((w) => w.length >= 2);
  if (words.length === 0) return [{ text, match: false }];
  const folded = fold(text);
  // fold() garde la longueur des caractères précomposés courants : positions alignées avec le texte d'origine.
  const marks = new Array<boolean>(text.length).fill(false);
  for (const w of words) {
    let at = folded.indexOf(w);
    while (at >= 0) {
      for (let i = at; i < at + w.length && i < marks.length; i++) marks[i] = true;
      at = folded.indexOf(w, at + w.length);
    }
  }
  const parts: { text: string; match: boolean }[] = [];
  for (let i = 0; i < text.length; i++) {
    const last = parts[parts.length - 1];
    if (last && last.match === marks[i]) last.text += text[i];
    else parts.push({ text: text[i]!, match: marks[i]! });
  }
  return parts;
}
