import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router";
import { api, call } from "../api/client";
import { sessionStore, type AuthResponse } from "./session";
import { clearAllRecent } from "../search/search";
import { disablePush } from "../notifications/notifications";

/** Nouvelle paire de tokens renvoyée par l'API (connexion, vérification, changement de classe…). */
export function useApplyAuth() {
  return (auth: AuthResponse) => sessionStore.set(auth);
}

export function useLogout() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  return useMutation({
    // Cet appareil ne reçoit plus les push du compte (avant la déconnexion : la requête a besoin du jeton).
    mutationFn: async () => { await disablePush().catch(() => undefined); return call(api.POST("/api/auth/logout")); },
    onSettled: () => {
      clearAllRecent(); // recherches récentes : effacées à la déconnexion
      sessionStore.clear();
      queryClient.clear();
      navigate("/connexion", { replace: true });
    },
  });
}

export function useLogoutAll() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  return useMutation({
    mutationFn: async () => { await disablePush().catch(() => undefined); return call(api.POST("/api/auth/logout-all")); },
    onSuccess: () => {
      clearAllRecent();
      sessionStore.clear();
      queryClient.clear();
      navigate("/connexion", { replace: true, state: { notice: "Vous avez été déconnecté de tous vos appareils." } });
    },
  });
}
