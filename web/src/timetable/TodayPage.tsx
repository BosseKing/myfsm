import { useEffect, useState } from "react";
import { Link, useLocation } from "react-router";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { Alert, ErrorAlert, Loading } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";
import { SessionRow, TimetableStatusMessage } from "./components";
import {
  addDays, formatDelay, formatLongDay, formatWeekday, nowInTunis, toMinutes, useMyTimetable, type MyTimetable, type Session,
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

/** Première séance après aujourd'hui dans une semaine donnée. */
function firstAfter(data: MyTimetable | undefined, today: string): Upcoming | null {
  for (const day of data?.days ?? []) {
    if (day.date > today && day.sessions[0]) return { date: day.date, session: day.sessions[0] };
  }
  return null;
}

/** Page d'accueil connectée : les cours du jour de ma classe, le cours en cours ou le prochain mis en avant. */
export function TodayPage() {
  const user = useMe();
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const now = useNow();
  const week = useMyTimetable();

  const data = week.data;
  const today = data?.week?.today ?? now.date;
  const day = data?.days.find((d) => d.date === today);
  const sessions = day?.sessions ?? [];
  const current = sessions.find((s) => toMinutes(s.start) <= now.minutes && now.minutes < toMinutes(s.end));
  const next = sessions.find((s) => toMinutes(s.start) > now.minutes);

  // Plus de cours aujourd'hui : prochain cours plus tard dans la semaine, sinon la semaine suivante.
  const laterThisWeek = data?.status === "available" ? firstAfter(data, today) : null;
  const needNextWeek = data?.status === "available" && !current && !next && !laterThisWeek;
  const nextWeek = useMyTimetable(data?.week ? addDays(data.week.monday, 7) : null, needNextWeek);
  const upcoming = !current && !next ? laterThisWeek ?? firstAfter(nextWeek.data, today) : null;
  const available = data?.status === "available";

  const subtitle = [formatLongDay(today), available && data?.week ? `Semaine ${data.week.parity}` : null, data?.group?.fullName]
    .filter(Boolean).join(" · ");

  const noteFor = (s: Session) => {
    if (s === current) return `En cours · fin dans ${formatDelay(toMinutes(s.end) - now.minutes)}`;
    if (s === next && !current) return `Prochain cours · dans ${formatDelay(toMinutes(s.start) - now.minutes)}`;
    return undefined;
  };

  return (
    <main className="page">
      <header className="page-header">
        <p className="muted small">{subtitle}</p>
        <h1>Aujourd'hui</h1>
      </header>

      <div className="stack">
        {notice && <Alert kind="success">{notice}</Alert>}
        {isStudent(user) && !user.isVerified && (
          <Alert kind="info">
            Accès limité tant que ton adresse @{UNIVERSITY_DOMAIN} n'est pas confirmée.{" "}
            <Link to="/verification">Vérifier mon compte</Link>
          </Alert>
        )}

        {week.isPending ? <Loading label="Chargement…" /> : week.isError ? <ErrorAlert error={week.error} /> : data && !available ? (
          <TimetableStatusMessage data={data} />
        ) : sessions.length === 0 ? (
          <section className="tt-empty tt-empty-left">
            <h2>{day && !day.inPeriod ? "Pas de cours publié aujourd'hui" : "Pas de cours aujourd'hui"}</h2>
            <div className="tt-empty-body">
              {upcoming ? (
                <p>Prochain cours : {formatWeekday(upcoming.date)} {Number(upcoming.date.slice(8))} à <span className="tabular">{upcoming.session.start}</span>, {upcoming.session.subject}.</p>
              ) : nextWeek.isFetching ? <p>Recherche du prochain cours…</p> : <p>Aucun autre cours cette semaine.</p>}
            </div>
          </section>
        ) : (
          <div className="session-list">
            {sessions.map((s) => (
              <SessionRow key={s.id} session={s} note={noteFor(s)}
                state={s === current ? "current" : toMinutes(s.end) <= now.minutes ? "past" : undefined} />
            ))}
            {!current && !next && upcoming && (
              <p className="muted small session-list-footer">
                Fini pour aujourd'hui. Prochain cours : {formatWeekday(upcoming.date)} à {upcoming.session.start}, {upcoming.session.subject}.
              </p>
            )}
          </div>
        )}

        {available && <Link className="btn btn-secondary btn-block" to="/emploi-du-temps">Voir la semaine</Link>}
      </div>
    </main>
  );
}
