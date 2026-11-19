import { useSyncExternalStore } from "react";

/** Apparence choisie : « Système » suit le réglage du téléphone ou de l'ordinateur. */
export type ThemeChoice = "system" | "light" | "dark";

const KEY = "myfsm-theme";
const listeners = new Set<() => void>();

function read(): ThemeChoice {
  try {
    const v = localStorage.getItem(KEY);
    return v === "light" || v === "dark" ? v : "system";
  } catch {
    return "system";
  }
}

let current: ThemeChoice = read();

/** Applique le thème à la page (attribut data-theme et couleur de la barre du navigateur). */
export function applyTheme(choice: ThemeChoice) {
  const root = document.documentElement;
  if (choice === "system") delete root.dataset.theme;
  else root.dataset.theme = choice;
  const dark = choice === "dark" || (choice === "system" && matchMedia("(prefers-color-scheme: dark)").matches);
  document.querySelectorAll('meta[name="theme-color"]').forEach((m) => m.setAttribute("content", dark ? "#17161f" : "#ffffff"));
}

export function setTheme(choice: ThemeChoice) {
  current = choice;
  try {
    if (choice === "system") localStorage.removeItem(KEY);
    else localStorage.setItem(KEY, choice);
  } catch { /* stockage indisponible : le choix vaut pour la session */ }
  applyTheme(choice);
  listeners.forEach((l) => l());
}

export function useTheme(): ThemeChoice {
  return useSyncExternalStore((l) => { listeners.add(l); return () => listeners.delete(l); }, () => current);
}

export const THEMES: [ThemeChoice, string][] = [["light", "Clair"], ["dark", "Sombre"], ["system", "Système"]];

// Le système change (ex. : passage en mode nuit) : on met à jour la barre du navigateur.
if (typeof window !== "undefined") {
  matchMedia("(prefers-color-scheme: dark)").addEventListener?.("change", () => { if (current === "system") applyTheme("system"); });
  applyTheme(current);
}
