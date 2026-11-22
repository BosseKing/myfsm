import { useQuery } from "@tanstack/react-query";
import { api, call, refreshSession, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { sessionStore } from "../auth/session";
import { compressPhoto } from "../resources/resources";

export type CommunitySummary = Schemas["CommunitySummary"];
export type CommunityDetail = Schemas["CommunityDetail"];
export type CommunityKind = Schemas["CommunityKind"];
export type ClubCategory = Schemas["ClubCategory"];
export type CommunityRole = Schemas["CommunityRole"];
export type Membership = Schemas["Membership"];
export type PostDto = Schemas["PostDto"];
export type FeedPost = Schemas["FeedPost"];
export type PersonDto = Schemas["PersonDto"];
export type ReportedItem = Schemas["ReportedItem"];

export const CLUB_CATEGORIES: [ClubCategory, string][] = [
  ["Culture", "Culture"],
  ["Sciences", "Sciences"],
  ["Sport", "Sport"],
  ["Entraide", "Entraide"],
  ["Engagement", "Engagement"],
  ["Loisirs", "Loisirs"],
  ["Autre", "Autre"],
];
export const categoryLabel = (c?: ClubCategory | null) => CLUB_CATEGORIES.find(([k]) => k === c)?.[1] ?? "";

/** Libellé du rôle : « Responsable » (club) / « Créateur » (groupe), « Administrateur », « Rédacteur ». */
export function roleLabel(role: CommunityRole, kind: CommunityKind) {
  if (role === "Responsable") return kind === "Club" ? "Responsable" : "Créateur";
  if (role === "Admin") return "Administrateur";
  if (role === "Redacteur") return "Rédacteur";
  return null;
}

export const communityPath = (c: { kind: CommunityKind | string; slug: string }) =>
  `${c.kind === "Club" ? "/clubs" : "/groupes"}/${c.slug}`;

export const memberCount = (n: number) => `${n} membre${n > 1 ? "s" : ""}`;
export const followerCount = (n: number) => `${n} abonné${n > 1 ? "s" : ""}`;

export function formatBytes(bytes: number) {
  if (bytes <= 0) return "0 Mo";
  if (bytes >= 1024 ** 3) return `${(bytes / 1024 ** 3).toFixed(1).replace(".", ",")} Go`;
  if (bytes >= 1024 ** 2) return `${Math.round(bytes / 1024 ** 2)} Mo`;
  return `${Math.max(1, Math.round(bytes / 1024))} Ko`;
}

/** Initiales pour l'avatar d'un club ou d'un groupe sans logo. */
export const initials = (name: string) =>
  name.split(/\s+/).filter((w) => w.length > 2 || /^[A-Z]/.test(w)).slice(0, 2).map((w) => w[0]!.toUpperCase()).join("") || name[0]!.toUpperCase();

export function useCommunity(kind: CommunityKind, slug: string) {
  return useQuery({
    queryKey: ["communities", "detail", kind, slug],
    queryFn: () => kind === "Club"
      ? call(api.GET("/api/communities/clubs/by-slug/{slug}", { params: { path: { slug } } }))
      : call(api.GET("/api/communities/groups/by-slug/{slug}", { params: { path: { slug } } })),
    retry: false,
  });
}

// ---------- Envois (avec progression) ----------

export async function sendMultipart<T>(url: string, fields: Record<string, string>, file: File, onProgress?: (ratio: number) => void, tooLarge = "Fichier trop lourd."): Promise<T> {
  const send = () =>
    new Promise<{ status: number; body: unknown }>((resolve, reject) => {
      const form = new FormData();
      for (const [k, v] of Object.entries(fields)) form.append(k, v);
      form.append("file", file, file.name);
      const xhr = new XMLHttpRequest();
      xhr.open("POST", url);
      const token = sessionStore.token();
      if (token) xhr.setRequestHeader("Authorization", `Bearer ${token}`);
      xhr.upload.onprogress = (e) => e.lengthComputable && onProgress?.(e.loaded / e.total);
      xhr.onload = () => {
        let body: unknown = null;
        try { body = JSON.parse(xhr.responseText); } catch { /* corps vide */ }
        resolve({ status: xhr.status, body });
      };
      xhr.onerror = () => reject(ApiError.network());
      xhr.send(form);
    });
  let result = await send();
  if (result.status === 401 && (await refreshSession())) result = await send();
  if (result.status === 413 && !result.body) throw new ApiError(tooLarge, 413, "file_too_large", {}, {});
  if (result.status < 200 || result.status >= 300) throw ApiError.fromResponse(result.status, result.body);
  return result.body as T;
}

/** Image de publication (compressée dans le navigateur, puis sans EXIF côté serveur). */
export async function uploadPostImage(communityId: string, file: File, onProgress?: (r: number) => void) {
  return sendMultipart<Schemas["UploadedImageResponse"]>("/api/posts/images", { communityId }, await compressPhoto(file), onProgress);
}

export async function uploadLogo(file: File) {
  return sendMultipart<Schemas["UploadedImageResponse"]>("/api/communities/images", {}, await compressPhoto(file));
}

/** Vidéo d'un club (≤ 2 min, ≤ 200 Mo), envoyée telle quelle puis recompressée sur le serveur. */
export function uploadVideo(communityId: string, file: File, onProgress: (r: number) => void) {
  return sendMultipart<Schemas["UploadedVideoResponse"]>("/api/posts/videos", { communityId }, file, onProgress,
    "Vidéo trop lourde : 200 Mo au maximum.");
}

/** Durée d'une vidéo lue dans le navigateur (vérification avant l'envoi). */
export function videoDuration(file: File): Promise<number | null> {
  return new Promise((resolve) => {
    const url = URL.createObjectURL(file);
    const video = document.createElement("video");
    video.preload = "metadata";
    video.onloadedmetadata = () => { URL.revokeObjectURL(url); resolve(Number.isFinite(video.duration) ? video.duration : null); };
    video.onerror = () => { URL.revokeObjectURL(url); resolve(null); };
    video.src = url;
  });
}
