import { useQuery } from "@tanstack/react-query";
import { api, call } from "../api/client";

/**
 * Logo de la Faculté des Sciences de Monastir : affiché seulement si le serveur l'active (FSM_BRANDING_ENABLED,
 * accord de la faculté). Tant que la réponse n'est pas arrivée, ou en cas d'erreur : désactivé (jamais de logo par défaut).
 */
export function useFsmBranding(): boolean {
  return useAppConfig().data?.fsmBranding === true;
}

/** Réglages publics de l'interface (logo de la faculté, liens des applications mobiles). */
export function useAppConfig() {
  return useQuery({
    queryKey: ["app-config"],
    queryFn: () => call(api.GET("/api/app/config")),
    staleTime: Infinity,
    retry: 1,
  });
}

/** Logo de la faculté, seulement si le serveur l'active (sinon rien). */
export function FacultyMark({ size = 28 }: { size?: number }) {
  const enabled = useFsmBranding();
  if (!enabled) return null;
  return (
    <span className="faculty-mark">
      <img src="/fsm-logo.webp" alt="" width={size} height={size} />
      <span>Faculté des Sciences de Monastir</span>
    </span>
  );
}
