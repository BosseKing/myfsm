import { useQuery } from "@tanstack/react-query";
import { api, call, refreshSession, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { sessionStore } from "../auth/session";

export type CourseSummary = Schemas["CourseSummary"];
export type CourseDetail = Schemas["CourseDetail"];
export type CourseFile = Schemas["CourseFileDto"];
export type AssignmentSummary = Schemas["AssignmentSummary"];
export type AssignmentDetail = Schemas["AssignmentDetail"];
export type MySubmission = Schemas["MySubmission"];
export type SubmissionStatus = NonNullable<Schemas["SubmissionStatus"]>;
export type SubmissionRow = Schemas["SubmissionRow"];
export type SubmissionTable = Schemas["SubmissionTable"];
export type VersionDto = Schemas["VersionDto"];
export type GroupsView = Schemas["GroupsView"];
export type StudentGroup = Schemas["StudentGroupDto"];
export type FilePurpose = Schemas["FilePurpose"];
export type Semester = Schemas["Semester"];

export const STATUS_LABELS: Record<SubmissionStatus, string> = {
  ARendre: "À rendre",
  Rendu: "Rendu",
  RenduEnRetard: "Rendu en retard",
  NonRendu: "Non rendu",
  Note: "Noté",
};

/** Couleur de la pastille de statut (rôle fixe des couleurs du design system). */
export const STATUS_BADGE: Record<SubmissionStatus, string> = {
  ARendre: "",
  Rendu: "badge-success",
  RenduEnRetard: "badge-warning",
  NonRendu: "badge-danger",
  Note: "badge-primary",
};

export const coursePath = (id: string) => `/cours/${id}`;
export const assignmentPath = (courseId: string, id: string) => `/cours/${courseId}/devoirs/${id}`;

// ---------- Dates (heure de Tunis) ----------

const tunisDate = new Intl.DateTimeFormat("fr-FR", { timeZone: "Africa/Tunis", weekday: "short", day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });
const tunisFull = new Intl.DateTimeFormat("fr-FR", { timeZone: "Africa/Tunis", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit", second: "2-digit" });

/** « lun. 1 déc., 23:59 » (heure de Tunis). */
export const formatDue = (iso: string) => tunisDate.format(new Date(iso));

/** Accusé de réception : à la seconde près. */
export const formatExact = (iso: string) => tunisFull.format(new Date(iso));

/** Champ « datetime-local » rempli en heure de Tunis (« 2026-12-01T23:59 »). */
export function toTunisInput(iso: string | null | undefined): string {
  if (!iso) return "";
  const parts = new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Tunis", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23" })
    .formatToParts(new Date(iso)).reduce<Record<string, string>>((acc, p) => ({ ...acc, [p.type]: p.value }), {});
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
}

/** Temps restant avant la date limite : « dans 3 j », « dans 5 h », « dépassée ». */
export function dueIn(iso: string): string {
  const ms = new Date(iso).getTime() - Date.now();
  if (ms <= 0) return "date limite dépassée";
  const hours = Math.floor(ms / 3_600_000);
  if (hours < 1) return `dans ${Math.max(1, Math.round(ms / 60_000))} min`;
  if (hours < 48) return `dans ${hours} h`;
  return `dans ${Math.round(hours / 24)} j`;
}

export function formatSize(bytes: number): string {
  if (bytes >= 1024 * 1024 * 1024) return `${(bytes / 1024 / 1024 / 1024).toLocaleString("fr-FR", { maximumFractionDigits: 1 })} Go`;
  if (bytes >= 1024 * 1024) return `${(bytes / 1024 / 1024).toLocaleString("fr-FR", { maximumFractionDigits: 1 })} Mo`;
  return `${Math.max(1, Math.round(bytes / 1024))} Ko`;
}

export const points = (value: number | null | undefined) => (value == null ? "—" : value.toLocaleString("fr-FR", { maximumFractionDigits: 2 }));

// ---------- Requêtes ----------

export function useClassroomMe(enabled = true) {
  return useQuery({ queryKey: ["classroom", "me"], queryFn: () => call(api.GET("/api/classroom/me")), enabled, staleTime: 5 * 60_000, retry: false });
}

export function useCourses() {
  return useQuery({ queryKey: ["classroom", "courses"], queryFn: () => call(api.GET("/api/classroom/courses")) });
}

export function useCourse(id: string) {
  return useQuery({ queryKey: ["classroom", "course", id], queryFn: () => call(api.GET("/api/classroom/courses/{id}", { params: { path: { id } } })) });
}

export function useToDo(days?: number, enabled = true) {
  return useQuery({
    queryKey: ["classroom", "todo", days ?? "all"],
    queryFn: () => call(api.GET("/api/classroom/todo", { params: { query: { days } } })),
    enabled,
  });
}

/** Ouvre un fichier du cours (aperçu ou téléchargement) avec une URL signée de 5 minutes. */
export async function openCourseFile(id: string, download: boolean) {
  const win = download ? null : window.open("about:blank", "_blank");
  try {
    const { url } = await call(api.GET("/api/classroom/files/{id}/url", { params: { path: { id }, query: { download } } }));
    if (win) win.location.href = url;
    else window.location.href = url;
  } catch (e) {
    win?.close();
    throw e;
  }
}

/** Envoi d'un fichier (ou de photos assemblées en un PDF par le serveur), avec la progression. */
export async function uploadCourseFiles(courseId: string, purpose: FilePurpose, files: File[], onProgress?: (ratio: number) => void): Promise<CourseFile> {
  const send = () =>
    new Promise<{ status: number; body: unknown }>((resolve, reject) => {
      const form = new FormData();
      for (const f of files) form.append("files", f, f.name);
      const xhr = new XMLHttpRequest();
      xhr.open("POST", `/api/classroom/courses/${courseId}/files?purpose=${purpose}`);
      const token = sessionStore.token();
      if (token) xhr.setRequestHeader("Authorization", `Bearer ${token}`);
      xhr.upload.onprogress = (e) => { if (e.lengthComputable) onProgress?.(e.loaded / e.total); };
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
    throw new ApiError("Fichier trop lourd : 25 Mo au maximum.", 413, "file_too_large", {}, {});
  }
  if (result.status < 200 || result.status >= 300) throw ApiError.fromResponse(result.status, result.body);
  return result.body as CourseFile;
}

export const SUBMISSION_ACCEPT = ".pdf,.jpg,.jpeg,.png,.docx,.pptx,.zip,application/pdf,image/jpeg,image/png,application/zip";
export const SUPPORT_ACCEPT = ".pdf,.jpg,.jpeg,.png,.docx,.pptx,application/pdf,image/jpeg,image/png";
