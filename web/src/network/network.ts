import { useQuery } from "@tanstack/react-query";
import { api, call, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { isStudent, useCurrentUser } from "../auth/session";
import { sendMultipart } from "../communities/communities";
import { compressPhoto } from "../resources/resources";

export type ProfileView = Schemas["ProfileView"];
export type PersonCard = Schemas["PersonCard"];
export type NetworkPost = Schemas["NetworkPost"];
export type NetworkAuthor = Schemas["NetworkAuthor"];
export type NetworkVisibility = Schemas["NetworkVisibility"];
export type NetworkComment = Schemas["NetworkCommentDto"];
export type RequestDto = Schemas["RequestDto"];
export type SuggestionDto = Schemas["SuggestionDto"];
export type ConnectionDto = Schemas["ConnectionDto"];
export type RequestPolicy = Schemas["RequestPolicy"];
export type ConnectionsVisibility = Schemas["ConnectionsVisibility"];
export type NetworkReportTarget = Schemas["NetworkReportTarget"];

/** Adresse d'un profil (null : compte bloqué ou introuvable, pas de lien). */
export const profilePath = (handle?: string | null) => (handle ? `/membres/${handle}` : null);
export const postPath = (id: string) => `/reseau/publications/${id}`;

export const VISIBILITIES: [NetworkVisibility, string, string][] = [
  ["Connexions", "Mes connexions", "Visible par tes connexions seulement"],
  ["Fsm", "Toute la FSM", "Visible par tous les comptes vérifiés de la fac"],
];
export const visibilityLabel = (v: NetworkVisibility) => VISIBILITIES.find(([k]) => k === v)?.[1] ?? v;

export const REQUEST_POLICIES: [RequestPolicy, string][] = [
  ["TousLesComptes", "Tout le monde"],
  ["ConnexionsDeMesConnexions", "Les connexions de mes connexions"],
];
export const CONNECTION_VISIBILITIES: [ConnectionsVisibility, string][] = [
  ["TousLesComptes", "Tout le monde"],
  ["MesConnexions", "Mes connexions"],
  ["MoiSeul", "Moi seul"],
];

export const plural = (n: number, one: string, many = `${one}s`) => `${n} ${n > 1 ? many : one}`;

/** Le réseau est réservé aux comptes vérifiés (étudiants vérifiés, enseignants, administration). */
export function useNetworkAllowed() {
  const user = useCurrentUser();
  return !isStudent(user) || user.isVerified;
}

/** Mon profil (adresse, photo) : utilisé par le menu, la zone « Publier » et les commentaires. */
export function useMyProfile() {
  const allowed = useNetworkAllowed();
  return useQuery({
    queryKey: ["network", "me"],
    queryFn: () => call(api.GET("/api/me/profile")),
    enabled: allowed,
    staleTime: 5 * 60_000,
    retry: (n, e) => n < 1 && !(e instanceof ApiError && e.status === 403),
  });
}

/** Invitations reçues (pastille de l'onglet Réseau). */
export function useNetworkSummary() {
  const allowed = useNetworkAllowed();
  return useQuery({
    queryKey: ["network", "summary"],
    queryFn: () => call(api.GET("/api/connections/summary")),
    enabled: allowed,
    refetchInterval: 120_000,
    retry: false,
  });
}

export async function uploadNetworkImage(file: File, onProgress?: (r: number) => void) {
  return sendMultipart<Schemas["UploadedImage"]>("/api/network/posts/images", {}, await compressPhoto(file), onProgress);
}

/** Photo ou bannière déjà recadrée dans le navigateur (JPEG). */
export function uploadPicture(kind: "avatar" | "banner", blob: Blob) {
  const file = new File([blob], kind === "avatar" ? "photo.jpg" : "banniere.jpg", { type: "image/jpeg" });
  return sendMultipart<ProfileView>(`/api/me/profile/${kind}`, {}, file);
}

const VISIBILITY_KEY = "myfsm-post-visibility";
export function rememberedVisibility(): NetworkVisibility {
  try { return (localStorage.getItem(VISIBILITY_KEY) as NetworkVisibility | null) ?? "Fsm"; } catch { return "Fsm"; }
}
export function rememberVisibility(v: NetworkVisibility) {
  try { localStorage.setItem(VISIBILITY_KEY, v); } catch { /* navigation privée */ }
}

/** Libellé de la raison « Se connecter » impossible. */
export function cannotRequestLabel(p: ProfileView) {
  switch (p.cannotRequestReason) {
    case "policy": return "Cette personne n'accepte que les demandes des connexions de ses connexions.";
    case "cooldown": return p.cooldownUntil ? `Nouvelle demande possible à partir du ${new Date(p.cooldownUntil).toLocaleDateString("fr-FR")}.` : "Nouvelle demande possible plus tard.";
    case "limit": return "Limite de demandes atteinte : réessaie plus tard.";
    default: return null;
  }
}

export { openMediaSession, useMediaSession } from "./media";
