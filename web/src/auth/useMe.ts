import { useQuery } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { sessionStore, useCurrentUser, type CurrentUser } from "./session";

/**
 * Profil de l'utilisateur connecté. La session est la seule source de vérité : GET /api/auth/me est
 * rappelé à l'affichage et ne met à jour la session qu'avec une réponse fraîche du serveur (jamais
 * avec une donnée en cache, qui pourrait être plus ancienne que les tokens reçus entre-temps).
 */
export function useMe(): CurrentUser {
  const user = useCurrentUser();
  useQuery({
    queryKey: ["me"],
    queryFn: async () => {
      const me = await call(api.GET("/api/auth/me"));
      sessionStore.setUser(me);
      return me;
    },
    staleTime: 0,
  });
  return user;
}
