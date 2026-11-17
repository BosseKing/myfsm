import { useEffect, useState } from "react";
import { Link, useLocation } from "react-router";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { Alert, ErrorAlert, Loading } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";
import { SessionCard, TimetableStatusMessage } from "./components";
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

/** Prochaine séance après aujourd'hui dans une semaine donnée. */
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

  return (
    <main className="page today">
      <header className="today-head">
        <div>
          <p className="today-date">{formatLongDay(today)}</p>
          <h1>Bonjour {user.firstName}</h1>
        </div>
        {data?.week && data.status === "available" && <span className="week-badge">Semaine {data.week.parity}</span>}
      </header>

      <div className="stack">
        {notice && <Alert kind="success">{notice}</Alert>}
        {isStudent(user) && !user.isVerified && (
          <Alert kind="warning">
            <strong>Accès limité.</strong> Confirme ton adresse @{UNIVERSITY_DOMAIN} pour profiter de tout myFsm.{" "}
            <Link to="/verification">Vérifier mon compte</Link>
          </Alert>
        )}

        {week.isPending ? <Loading label="Chargement de ton emploi du temps…" /> : week.isError ? <ErrorAlert error={week.error} /> : data && data.status !== "available" ? (
          <TimetableStatusMessage data={data} />
        ) : (
          <>
            {data?.group && <p className="muted small today-class">Classe {data.group.fullName}</p>}

            {current && (
              <Highlight label="En cours" detail={`fin dans ${formatDelay(toMinutes(current.end) - now.minutes)}`} session={current}
                progress={(now.minutes - toMinutes(current.start)) / (toMinutes(current.end) - toMinutes(current.start))} />
            )}
            {!current && next && (
              <Highlight label="Prochain cours" detail={`dans ${formatDelay(toMinutes(next.start) - now.minutes)}`} session={next} />
            )}

            {sessions.length === 0 ? (
              <section className="card tt-rest">
                <h2>{day && !day.inPeriod ? "Pas de cours publié aujourd'hui" : "Pas de cours aujourd'hui"}</h2>
                {upcoming ? (
                  <p>Prochain cours : <strong>{formatWeekday(upcoming.date)} {upcoming.date.slice(8)} à {upcoming.session.start}</strong>, {upcoming.session.subject}.</p>
                ) : nextWeek.isFetching ? <p className="muted">Recherche du prochain cours…</p> : <p className="muted">Aucun autre cours cette semaine.</p>}
              </section>
            ) : (
              <section>
                <h2 className="today-section-title">Aujourd'hui</h2>
                <div className="session-list">
                  {sessions.map((s) => (
                    <SessionCard key={s.id} session={s}
                      state={s === current ? "current" : s === next && !current ? "next" : toMinutes(s.end) <= now.minutes ? "past" : undefined} />
                  ))}
                </div>
                {!current && !next && upcoming && (
                  <p className="muted small">Fini pour aujourd'hui. Prochain cours : {formatWeekday(upcoming.date)} à {upcoming.session.start}, {upcoming.session.subject}.</p>
                )}
              </section>
            )}

            <Link className="btn btn-secondary btn-block" to="/emploi-du-temps">Voir la semaine →</Link>
          </>
        )}
      </div>
    </main>
  );
}

function Highlight({ label, detail, session, progress }: { label: string; detail: string; session: Session; progress?: number }) {
  return (
    <section className={`highlight ${progress !== undefined ? "highlight-now" : ""}`} aria-live="polite">
      <p className="highlight-label"><span className="pulse" aria-hidden /> {label} · {detail}</p>
      <h2>{session.subject}{session.kind && <span className="highlight-kind">{session.kind}</span>}</h2>
      <p className="highlight-meta">
        {session.start} – {session.end}
        {session.rooms.length > 0 && <> · {session.rooms.join(", ")}</>}
        {session.subgroup && <> · {session.subgroup}</>}
      </p>
      {session.teachers.length > 0 && <p className="highlight-meta">{session.teachers.join(", ")}</p>}
      {progress !== undefined && (
        <div className="progress" role="progressbar" aria-valuenow={Math.round(progress * 100)} aria-valuemin={0} aria-valuemax={100}>
          <span style={{ width: `${Math.min(100, Math.max(0, progress * 100))}%` }} />
        </div>
      )}
    </section>
  );
}
