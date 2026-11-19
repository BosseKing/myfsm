import { useQuery } from "@tanstack/react-query";
import { api, call, refreshSession, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { sessionStore, type CurrentUser } from "../auth/session";
import { compressPhoto } from "../resources/resources";

export type AnnouncementSummary = Schemas["AnnouncementSummary"];
export type AnnouncementDetail = Schemas["AnnouncementDetail"];
export type AnnouncementCategory = Schemas["AnnouncementCategory"];
export type AuthorRole = Schemas["AuthorRole"];
export type TargetKind = Schemas["TargetKind"];
export type TargetRequest = Schemas["TargetRequest"];
export type TargetDto = Schemas["TargetDto"];
export type CommentDto = Schemas["CommentDto"];
export type FeedItem = Schemas["FeedItem"];
export type FeedPage = Schemas["FeedPage"];
export type FeedFilter = Schemas["FeedFilter"];
export type UploadedAttachment = Schemas["UploadedAttachmentResponse"];
export type ReportReason = Schemas["ReportReason"];
export type ReportedComment = Schemas["ReportedCommentItem"];

export const CATEGORIES: [AnnouncementCategory, string][] = [
  ["Information", "Information"],
  ["Examen", "Examen"],
  ["ChangementEmploiDuTemps", "Changement d'emploi du temps"],
  ["Absence", "Absence"],
  ["Evenement", "Événement"],
];
export const categoryLabel = (c: AnnouncementCategory) => CATEGORIES.find(([k]) => k === c)?.[1] ?? c;

export const roleBadge = (r: AuthorRole | string) =>
  r === "Admin" ? "Administration" : r === "Enseignant" ? "Enseignant" : r === "Delegue" ? "Délégué" : null;

/** Motifs proposés pour une annonce ou un commentaire (même système que les ressources). */
export const CONTENT_REASONS: [ReportReason, string][] = [
  ["HorsSujet", "Hors sujet"],
  ["Inapproprie", "Inapproprié (insulte, harcèlement, spam)"],
  ["ContenuProtege", "Contenu protégé (droit d'auteur)"],
  ["Doublon", "Doublon"],
];
export const contentReasonLabel = (r: ReportReason) => CONTENT_REASONS.find(([k]) => k === r)?.[1] ?? r;

export const canPublish = (u: CurrentUser) =>
  u.role === "Admin" || u.role === "Enseignant" || (u.role === "Delegue" && u.isVerified);

/** « Toute la fac », « Filière »… : libellés des portées dans le formulaire. */
export const KIND_LABELS: Record<TargetKind, string> = {
  Fac: "Toute la fac",
  Filiere: "Une filière",
  Niveau: "Un niveau",
  Section: "Une section",
  Td: "Un groupe de TD",
  Classe: "Une classe",
};

/** Date « AAAA-MM-JJ » (champ date) → fin de journée, heure de Tunis (UTC+1, sans heure d'été). */
export const endOfDayTunis = (day: string) => `${day}T23:59:00+01:00`;

/** Date ISO → « AAAA-MM-JJ » à Tunis, pour pré-remplir un champ date. */
export function toDayTunis(iso: string | null | undefined): string {
  if (!iso) return "";
  const d = new Date(new Date(iso).getTime() + 60 * 60 * 1000);
  return d.toISOString().slice(0, 10);
}

export function addDaysTunis(days: number): string {
  return toDayTunis(new Date(Date.now() + days * 86_400_000).toISOString());
}

const relative = new Intl.RelativeTimeFormat("fr-FR", { numeric: "auto" });
const shortDate = new Intl.DateTimeFormat("fr-FR", { day: "numeric", month: "short" });
const shortDateYear = new Intl.DateTimeFormat("fr-FR", { day: "numeric", month: "short", year: "numeric" });

/** « à l'instant », « il y a 5 min », « il y a 3 h », « hier », puis « 12 nov. ». */
export function formatRelative(iso: string): string {
  const date = new Date(iso);
  const minutes = Math.round((Date.now() - date.getTime()) / 60_000);
  if (minutes < 1) return "à l'instant";
  if (minutes < 60) return relative.format(-minutes, "minute");
  const hours = Math.round(minutes / 60);
  if (hours < 24) return relative.format(-hours, "hour");
  if (hours < 48) return "hier";
  return (date.getFullYear() === new Date().getFullYear() ? shortDate : shortDateYear).format(date);
}

/** Compteur de l'onglet Accueil : rafraîchi au retour sur l'onglet et toutes les 2 minutes. */
export function useUnreadCount(enabled: boolean) {
  return useQuery({
    queryKey: ["feed", "unread"],
    queryFn: () => call(api.GET("/api/feed/unread-count")),
    enabled,
    retry: false,
    refetchInterval: 120_000,
    refetchOnWindowFocus: true,
  });
}

export function usePublishOptions(enabled = true) {
  return useQuery({
    queryKey: ["announcements", "options"],
    queryFn: () => call(api.GET("/api/announcements/options")),
    enabled,
    retry: false,
  });
}

/** Envoi d'une pièce jointe (photo compressée dans le navigateur), avec progression. */
export async function uploadAttachment(file: File, onProgress: (ratio: number) => void): Promise<UploadedAttachment> {
  const prepared = await compressPhoto(file);
  const send = () =>
    new Promise<{ status: number; body: unknown }>((resolve, reject) => {
      const form = new FormData();
      form.append("file", prepared, prepared.name);
      const xhr = new XMLHttpRequest();
      xhr.open("POST", "/api/announcements/files");
      const token = sessionStore.token();
      if (token) xhr.setRequestHeader("Authorization", `Bearer ${token}`);
      xhr.upload.onprogress = (e) => e.lengthComputable && onProgress(e.loaded / e.total);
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
  if (result.status === 413 && !result.body) {
    throw new ApiError("Fichier trop lourd : 20 Mo au maximum.", 413, "file_too_large", {}, {});
  }
  if (result.status < 200 || result.status >= 300) throw ApiError.fromResponse(result.status, result.body);
  return result.body as UploadedAttachment;
}

const kindLabels: Record<string, string> = { Pdf: "PDF", Jpeg: "JPG", Png: "PNG", Docx: "Word", Pptx: "PowerPoint" };
export function attachmentLabel(a: { kind: string; sizeBytes: number; pageCount?: number | null }) {
  const size = a.sizeBytes >= 1024 * 1024 ? `${(a.sizeBytes / 1024 / 1024).toFixed(1).replace(".", ",")} Mo` : `${Math.max(1, Math.round(a.sizeBytes / 1024))} Ko`;
  const pages = a.pageCount && a.kind === "Pdf" ? ` · ${a.pageCount} p.` : "";
  return `${kindLabels[a.kind] ?? a.kind} · ${size}${pages}`;
}
