import { useEffect, useState } from "react";
import { Link } from "react-router";
import { Icon } from "../components/Icon";
import { ErrorAlert, Loading } from "../components/ui";
import { KindPill, TimetableStatusMessage } from "./components";
import {
  addDays, formatDelay, formatWeekday, nowInTunis, toMinutes, useMyTimetable, type MyTimetable, type Session,
} from "./timetable";

/** Heure courante (Monastir), rafraîchie toutes les 30 s pour faire avancer « en cours / prochain ». */
function useNow() {
  const [now, setNow] = useState(() => nowInTunis());
  useEffect(() => {
    const timer = setInterval(() => setNow(nowInTunis()), 30_000);
    return () => clearInterval(timer);
  }, []);
  return now;
}

type Upcoming = { date: string; session: Session };

function firstAfter(data: MyTimetable | undefined, today: string): Upcoming | null {
  for (const day of data?.days ?? []) {
    if (day.date > today && day.sessions[0]) return { date: day.date, session: day.sessions[0] };
  }
  return null;
}

/**
 * Résumé « En ce moment » de l'emploi du temps, en haut du fil : cours en cours (avec progression),
 * prochain cours, ou journée terminée. Étudiants seulement (les autres n'ont pas de classe).
 */
export function NowSummary() {
  const now = useNow();
  const week = useMyTimetable();
  const data = week.data;
  const today = data?.week?.today ?? now.date;
  const day = data?.days.find((d) => d.date === today);
  const sessions = day?.sessions ?? [];
  const current = sessions.find((s) => toMinutes(s.start) <= now.minutes && now.minutes < toMinutes(s.end));
  const next = sessions.find((s) => toMinutes(s.start) > now.minutes);
  const available = data?.status === "available";

  const laterThisWeek = available ? firstAfter(data, today) : null;
  const needNextWeek = available && !current && !next && !laterThisWeek;
  const nextWeek = useMyTimetable(data?.week ? addDays(data.week.monday, 7) : null, needNextWeek);
  const upcoming = !current && !next ? laterThisWeek ?? firstAfter(nextWeek.data, today) : null;

  if (week.isPending) return <Loading label="Emploi du temps…" />;
  if (week.isError) return <ErrorAlert error={week.error} />;
  if (data && !available) return <TimetableStatusMessage data={data} />;
  return (
    <div className="now-summary">
      <NowCard current={current} next={next} upcoming={upcoming} now={now.minutes} inPeriod={day?.inPeriod ?? true} />
      <Link className="now-link" to="/emploi-du-temps">
        {sessions.length > 0 ? `Ma journée : ${sessions.length} séance${sessions.length > 1 ? "s" : ""}` : "Toute la semaine"}
        <Icon name="arrowRight" size={16} />
      </Link>
    </div>
  );
}

/** Date du jour (Monastir) et parité de la semaine, pour l'en-tête de l'accueil. */
export function useTodayHeading() {
  const now = useNow();
  const week = useMyTimetable();
  const data = week.data;
  return { date: data?.week?.today ?? now.date, parity: data?.status === "available" ? data.week?.parity : undefined };
}

/** Carte du moment : cours en cours (avec progression), prochain cours, ou journée terminée. */
function NowCard({ current, next, upcoming, now, inPeriod }: {
  current?: Session; next?: Session; upcoming: Upcoming | null; now: number; inPeriod: boolean;
}) {
  const session = current ?? next;
  if (!session) {
    return (
      <section className="now-card is-rest">
        <p className="now-label">{inPeriod ? "Plus de cours aujourd'hui" : "Pas de cours publié aujourd'hui"}</p>
        {upcoming ? (
          <>
            <h2>{upcoming.session.subject}</h2>
            <p className="now-meta">
              Prochain cours · {formatWeekday(upcoming.date)} {Number(upcoming.date.slice(8))} à {upcoming.session.start}
              {upcoming.session.rooms.length > 0 && <> · {upcoming.session.rooms.join(", ")}</>}
            </p>
          </>
        ) : <h2>Profite de ta journée</h2>}
      </section>
    );
  }

  const start = toMinutes(session.start);
  const end = toMinutes(session.end);
  return (
    <section className={`now-card${current ? " is-live" : ""}`} aria-live="polite">
      <p className="now-label">
        {current ? <><span className="live-dot" aria-hidden /> En cours · fin dans {formatDelay(end - now)}</> : <>Prochain cours · dans {formatDelay(start - now)}</>}
      </p>
      <h2>{session.subject}</h2>
      <p className="now-meta">
        <span className="tabular">{session.start} – {session.end}</span>
        {session.rooms.length > 0 && <> · {session.rooms.join(", ")}</>}
        {session.teachers.length > 0 && <> · {session.teachers.join(", ")}</>}
      </p>
      <div className="now-foot">
        <KindPill kind={session.kind} />
        {session.subgroup && <span className="now-tag">{session.subgroup}</span>}
      </div>
      {current && (
        <div className="progress" role="progressbar" aria-valuenow={Math.round(((now - start) / (end - start)) * 100)} aria-valuemin={0} aria-valuemax={100}>
          <span style={{ width: `${Math.min(100, Math.max(0, ((now - start) / (end - start)) * 100))}%` }} />
        </div>
      )}
    </section>
  );
}
