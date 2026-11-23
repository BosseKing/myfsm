import { useQuery } from "@tanstack/react-query";
import { api, call } from "../api/client";

/**
 * Logo de la Faculté des Sciences de Monastir : affiché seulement si le serveur l'active (FSM_BRANDING_ENABLED,
 * accord de la faculté). Tant que la réponse n'est pas arrivée, ou en cas d'erreur : désactivé (jamais de logo par défaut).
 */
export function useFsmBranding(): boolean {
  const config = useQuery({
    queryKey: ["app-config"],
    queryFn: () => call(api.GET("/api/app/config")),
    staleTime: Infinity,
    retry: 1,
  });
  return config.data?.fsmBranding === true;
}

export const UNOFFICIAL = "Projet étudiant, non officiel";

/** Logo de la faculté (si activé), sinon la mention « Projet étudiant, non officiel ». */
export function FacultyMark({ size = 28, unofficial = true }: { size?: number; unofficial?: boolean }) {
  const enabled = useFsmBranding();
  if (!enabled) return unofficial ? <span className="faculty-mark faculty-unofficial">{UNOFFICIAL}</span> : null;
  return (
    <span className="faculty-mark">
      <img src="/fsm-logo.webp" alt="" width={size} height={size} />
      <span>Faculté des Sciences de Monastir</span>
    </span>
  );
}
