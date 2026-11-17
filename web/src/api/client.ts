import createClient from "openapi-fetch";
import type { components, paths } from "./schema";
import { sessionStore } from "../auth/session";
import { ApiError } from "./errors";

export type Schemas = components["schemas"];

/** Routes où un 401 est une réponse normale (pas un token expiré). */
const NO_REFRESH = new Set(["/api/auth/login", "/api/auth/register", "/api/auth/refresh", "/api/auth/logout"]);

let refreshing: Promise<boolean> | null = null;

/**
 * Renouvelle la session avec le cookie de refresh. Un seul appel à la fois : le refresh token est
 * à usage unique (rotation), deux refresh simultanés invalideraient la session.
 */
export function refreshSession(): Promise<boolean> {
  refreshing ??= (async () => {
    try {
      const response = await fetch("/api/auth/refresh", { method: "POST", credentials: "same-origin" });
      if (!response.ok) {
        sessionStore.clear();
        return false;
      }
      sessionStore.set(await response.json());
      return true;
    } catch {
      sessionStore.clear();
      return false;
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}

function withToken(request: Request): Request {
  const token = sessionStore.token();
  if (token) request.headers.set("Authorization", `Bearer ${token}`);
  return request;
}

/** fetch avec le Bearer ; sur 401, un refresh puis un seul nouvel essai. */
async function authFetch(request: Request): Promise<Response> {
  const retry = request.clone();
  const response = await fetch(withToken(request));
  const path = new URL(request.url).pathname;
  if (response.status !== 401 || NO_REFRESH.has(path) || !sessionStore.token()) {
    return response;
  }
  return (await refreshSession()) ? fetch(withToken(retry)) : response;
}

/** Client typé, généré à partir de l'OpenAPI du backend (openapi/v1.json → schema.d.ts). */
export const api = createClient<paths>({
  baseUrl: window.location.origin,
  credentials: "same-origin",
  fetch: authFetch,
});

type FetchResult<T> = { data?: T; error?: unknown; response: Response };

/** Renvoie les données, ou lève une ApiError (code, detail, erreurs de validation). */
export async function call<T>(request: Promise<FetchResult<T>>): Promise<T> {
  let result: FetchResult<T>;
  try {
    result = await request;
  } catch {
    throw ApiError.network();
  }
  if (!result.response.ok) {
    throw ApiError.fromResponse(result.response.status, result.error);
  }
  return result.data as T;
}
