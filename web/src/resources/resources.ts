import { useQuery } from "@tanstack/react-query";
import { api, call, refreshSession, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { sessionStore } from "../auth/session";

export type ResourceItem = Schemas["ResourceListItem"];
export type ResourceDetail = Schemas["ResourceDetail"];
export type ResourceType = Schemas["ResourceType"];
export type ExamSession = Schemas["ExamSession"];
export type ReportReason = NonNullable<Schemas["ReportReason"]>;
export type UploadedFile = Schemas["UploadedFileResponse"];

export const TYPES: [ResourceType, string][] = [
  ["Cours", "Cours"],
  ["Resume", "Résumé"],
  ["TD", "TD"],
  ["TP", "TP"],
  ["Examen", "Examen"],
  ["Corrige", "Corrigé"],
  ["Autre", "Autre"],
];
export const typeLabel = (t: ResourceType) => TYPES.find(([k]) => k === t)?.[1] ?? t;
export const needsExam = (t: ResourceType) => t === "Examen" || t === "Corrige";

export const REASONS: [ReportReason, string][] = [
  ["HorsSujet", "Hors sujet"],
  ["Doublon", "Doublon"],
  ["Illisible", "Illisible"],
  ["ContenuProtege", "Contenu protégé (livre, document sous droit d'auteur)"],
  ["Inapproprie", "Inapproprié"],
];
export const reasonLabel = (r: ReportReason) => REASONS.find(([k]) => k === r)?.[1] ?? r;

export const levelLabel = (level: number) => `${level}${level === 1 ? "re" : "e"} année`;

const kindLabels: Record<string, string> = { Pdf: "PDF", Jpeg: "JPG", Png: "PNG", Docx: "Word", Pptx: "PowerPoint" };
/** Format court pour le pied d'un document : « PDF · 36 p. », « JPG ». */
export function formatLabel(item: Pick<ResourceItem, "fileKind" | "pageCount">) {
  const pages = item.pageCount && item.fileKind === "Pdf" ? ` · ${item.pageCount} p.` : "";
  return `${kindLabels[item.fileKind] ?? item.fileKind}${pages}`;
}
export function fileLabel(item: Pick<ResourceItem, "fileKind" | "fileSize" | "pageCount">) {
  const size = item.fileSize >= 1024 * 1024 ? `${(item.fileSize / 1024 / 1024).toFixed(1).replace(".", ",")} Mo` : `${Math.max(1, Math.round(item.fileSize / 1024))} Ko`;
  const pages = item.pageCount && item.fileKind === "Pdf" ? ` · ${item.pageCount} p.` : "";
  return `${kindLabels[item.fileKind] ?? item.fileKind} · ${size}${pages}`;
}

/** « Corrigé · 2025 · Rattrapage » */
export function typeLine(item: Pick<ResourceItem, "type" | "examYear" | "examSession">) {
  return [typeLabel(item.type), item.examYear, item.examSession === "Rattrapage" ? "Rattrapage" : item.examSession ? "Principale" : null]
    .filter(Boolean).join(" · ");
}

export function useCatalog(program?: string | null, level?: number | null, enabled = true) {
  return useQuery({
    enabled,
    queryKey: ["resources", "catalog", program ?? "me", level ?? "me"],
    queryFn: () => call(api.GET("/api/resources/catalog", { params: { query: program && level ? { program, level } : {} } })),
    retry: false,
  });
}

/** Le serveur répond 403 aux comptes non vérifiés : la page affiche l'invitation à se vérifier. */
export const isForbidden = (error: unknown) => error instanceof ApiError && error.status === 403;

// ---------- Envoi de fichiers (avec progression) ----------

/** Réduit une photo dans le navigateur (côté le plus long ≤ 2 000 px, JPEG 85 %) : envoi rapide, même en 3G. */
export async function compressPhoto(file: File): Promise<File> {
  if (!/^image\/(jpeg|png|webp|heic|heif)/.test(file.type) && !/\.(jpe?g|png|webp|heic)$/i.test(file.name)) return file;
  try {
    const bitmap = await createImageBitmap(file, { imageOrientation: "from-image" });
    const scale = Math.min(1, 2000 / Math.max(bitmap.width, bitmap.height));
    const canvas = document.createElement("canvas");
    canvas.width = Math.round(bitmap.width * scale);
    canvas.height = Math.round(bitmap.height * scale);
    canvas.getContext("2d")!.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, "image/jpeg", 0.85));
    return blob ? new File([blob], file.name.replace(/\.\w+$/, "") + ".jpg", { type: "image/jpeg" }) : file;
  } catch {
    return file; // format non décodable par le navigateur : le serveur vérifiera
  }
}

/** POST multipart avec suivi de progression (0 → 1). Renouvelle la session une fois si le token a expiré. */
export async function uploadFiles(files: File[], onProgress: (ratio: number) => void): Promise<UploadedFile> {
  const send = () =>
    new Promise<{ status: number; body: unknown }>((resolve, reject) => {
      const form = new FormData();
      for (const f of files) form.append("files", f, f.name);
      const xhr = new XMLHttpRequest();
      xhr.open("POST", "/api/resources/files");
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
    throw new ApiError("Envoi trop lourd : 20 Mo au maximum. Envoie moins de photos à la fois.", 413, "file_too_large", {}, {});
  }
  if (result.status < 200 || result.status >= 300) throw ApiError.fromResponse(result.status, result.body);
  return result.body as UploadedFile;
}
