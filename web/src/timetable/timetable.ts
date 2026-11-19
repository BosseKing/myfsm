import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { api, call, type Schemas } from "../api/client";

export type MyTimetable = Schemas["MyTimetableResponse"];
export type Session = Schemas["TimetableSessionDto"];
export type Day = Schemas["TimetableDayDto"];

/** Emploi du temps de ma classe pour la semaine contenant `week` (AAAA-MM-JJ), ou la semaine en cours. */
export function useMyTimetable(week?: string | null, enabled = true) {
  return useQuery({
    queryKey: ["timetable", "me", week ?? "current"],
    queryFn: () => call(api.GET("/api/timetable/me", { params: { query: week ? { week } : {} } })),
    staleTime: 5 * 60_000,
    enabled,
    // Pas encore d'emploi du temps : le serveur le récupère tout de suite ; la page se met à jour seule.
    refetchInterval: (query) => (query.state.data?.status === "not_synced" ? 4000 : false),
  });
}

// ---------- Dates (fuseau de la faculté) ----------

const TZ = "Africa/Tunis";
const partsFormat = new Intl.DateTimeFormat("en-CA", {
  timeZone: TZ, year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23",
});

/** Date (AAAA-MM-JJ) et minutes depuis minuit, à l'heure de Monastir. */
export function nowInTunis(at = new Date()) {
  const p = Object.fromEntries(partsFormat.formatToParts(at).map((x) => [x.type, x.value]));
  return { date: `${p.year}-${p.month}-${p.day}`, minutes: Number(p.hour) * 60 + Number(p.minute) };
}

export const toMinutes = (hhmm: string) => {
  const [h, m] = hhmm.split(":").map(Number);
  return (h ?? 0) * 60 + (m ?? 0);
};

/** Décale une date AAAA-MM-JJ de n jours (calcul en UTC, sans effet de fuseau). */
export function addDays(iso: string, days: number) {
  const d = new Date(`${iso}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

const utc = (iso: string) => new Date(`${iso}T12:00:00Z`);
const fmt = (options: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat("fr-FR", { timeZone: "UTC", ...options });
const longDay = fmt({ weekday: "long", day: "numeric", month: "long" });
const shortWeekday = fmt({ weekday: "short" });
const dayMonth = fmt({ day: "numeric", month: "short" });

export const formatLongDay = (iso: string) => capitalize(longDay.format(utc(iso)));
export const formatWeekday = (iso: string) => capitalize(shortWeekday.format(utc(iso)).replace(".", ""));
export const formatDayNumber = (iso: string) => String(utc(iso).getUTCDate());
export const formatDayMonth = (iso: string) => dayMonth.format(utc(iso)).replace(".", "");

export function formatWeekRange(monday: string) {
  const saturday = addDays(monday, 5);
  return `${formatDayMonth(monday)} – ${formatDayMonth(saturday)}`;
}

const capitalize = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

/** « dans 1 h 05 », « dans 25 min ». */
export function formatDelay(minutes: number) {
  if (minutes < 60) return `${minutes} min`;
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return m === 0 ? `${h} h` : `${h} h ${String(m).padStart(2, "0")}`;
}

export const kindLabels: Record<string, string> = { CR: "Cours", TD: "TD", TP: "TP" };

/** Heure courante (Monastir), rafraîchie toutes les 30 s pour faire avancer « en cours / prochain ». */
export function useNowTick() {
  const [now, setNow] = useState(() => nowInTunis());
  useEffect(() => {
    const timer = setInterval(() => setNow(nowInTunis()), 30_000);
    return () => clearInterval(timer);
  }, []);
  return now;
}
