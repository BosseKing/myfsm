import { useSyncExternalStore } from "react";
import type { components } from "../api/schema";

export type CurrentUser = components["schemas"]["CurrentUserResponse"];
export type AuthResponse = components["schemas"]["AuthResponse"];

export type Session =
  | { status: "loading" }
  | { status: "anonymous" }
  | { status: "authenticated"; token: string; user: CurrentUser };

/**
 * Session en mémoire uniquement : l'access token (15 min) n'est jamais stocké dans le navigateur.
 * Au rechargement de la page, il est recréé à partir du cookie de refresh (HttpOnly).
 */
let session: Session = { status: "loading" };
const listeners = new Set<() => void>();

function emit(next: Session) {
  session = next;
  listeners.forEach((l) => l());
}

export const sessionStore = {
  get: () => session,
  token: () => (session.status === "authenticated" ? session.token : null),
  set: (auth: AuthResponse) => emit({ status: "authenticated", token: auth.accessToken, user: auth.user }),
  setUser: (user: CurrentUser) => {
    if (session.status === "authenticated") emit({ ...session, user });
  },
  clear: () => emit({ status: "anonymous" }),
  subscribe: (listener: () => void) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};

export function useSession(): Session {
  return useSyncExternalStore(sessionStore.subscribe, sessionStore.get);
}

/** Utilisateur connecté (à utiliser sous une route protégée). */
export function useCurrentUser(): CurrentUser {
  const s = useSession();
  if (s.status !== "authenticated") throw new Error("useCurrentUser hors d'une route protégée.");
  return s.user;
}

export const isStudent = (u: CurrentUser) => u.role === "Etudiant" || u.role === "Delegue";
