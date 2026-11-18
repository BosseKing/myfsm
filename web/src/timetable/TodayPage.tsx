import { useEffect, useState } from "react";
import { Link, useLocation } from "react-router";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { Icon } from "../components/Icon";
import { Alert, ErrorAlert, Loading } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";
import { KindPill, SessionRow, TimetableStatusMessage } from "./components";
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

function firstAfter(data: MyTimetable | undefined, today: string): Upcoming | null {
  for (const day of data?.days ?? []) {
    if (day.date > today && day.sessions[0]) return { date: day.date, session: day.sessions[0] };
  }
  return null;
}

/** Accueil connecté : le cours du moment, la journée, et les rubriques du réseau. */
export function TodayPage() {
  const user = useMe();
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const now = useNow();
  const week = useMyTimetable();
  const student = isStudent(user);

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

  return (
    <main className="page page-home">
      <header className="home-head">
        <p className="home-date">
          {formatLongDay(today)}
          {available && data?.week && <span className="week-chip">Semaine {data.week.parity}</span>}
        </p>
        <h1>Salut {user.firstName}</h1>
      </header>

      {notice && <Alert kind="success">{notice}</Alert>}
      {student && !user.isVerified && (
        <Alert kind="warning">
          <strong>Accès limité.</strong> Confirme ton adresse @{UNIVERSITY_DOMAIN} pour profiter de tout myFsm.{" "}
          <Link to="/verification">Vérifier mon compte</Link>
        </Alert>
      )}

      <div className="home-grid">
        <div className="home-main">
          {week.isPending ? <Loading label="Chargement…" /> : week.isError ? <ErrorAlert error={week.error} /> : data && !available ? (
            <TimetableStatusMessage data={data} />
          ) : (
            <>
              <NowCard current={current} next={next} upcoming={upcoming} now={now.minutes} inPeriod={day?.inPeriod ?? true} />

              {sessions.length > 0 && (
                <section className="home-section">
                  <div className="section-head">
                    <h2>Aujourd'hui</h2>
                    <Link to="/emploi-du-temps">Toute la semaine <Icon name="arrowRight" size={16} /></Link>
                  </div>
                  <div className="session-list">
                    {sessions.map((s) => (
                      <SessionRow key={s.id} session={s}
                        state={s === current ? "current" : toMinutes(s.end) <= now.minutes ? "past" : undefined} />
                    ))}
                  </div>
                </section>
              )}
              {sessions.length === 0 && (
                <Link className="btn btn-secondary btn-block" to="/emploi-du-temps">Voir toute la semaine</Link>
              )}
            </>
          )}
        </div>

        <aside className="bento">
          {student && (
            <Link to="/profil" className="tile tone-mint">
              <span className="tile-icon"><Icon name="users" /></span>
              <span className="tile-label">Ma classe</span>
              <strong className="tile-value">{user.group?.fullName ?? "À choisir"}</strong>
            </Link>
          )}
          <Link to={student && !user.isVerified ? "/verification" : "/profil"} className="tile tone-sky">
            <span className="tile-icon"><Icon name="shield" /></span>
            <span className="tile-label">Mon compte</span>
            <strong className="tile-value">{!student || user.isVerified ? "Vérifié" : "À vérifier"}</strong>
          </Link>
          <Link to="/ressources" className="tile tone-violet">
            <span className="tile-icon"><Icon name="book" /></span>
            <span className="tile-label">Ressources</span>
            <strong className="tile-value">Cours, TD, examens</strong>
          </Link>
          {user.role === "Delegue" && user.isVerified && (
            <Link to="/delegue" className="tile tone-sun">
              <span className="tile-icon"><Icon name="users" /></span>
              <span className="tile-label">Délégué</span>
              <strong className="tile-value">Valider ma classe</strong>
            </Link>
          )}
          <section className="tile tile-wide tone-pink" aria-label="Bientôt sur myFsm">
            <span className="tile-label">Bientôt sur myFsm</span>
            <strong className="tile-value">Le réseau de la fac</strong>
            <ul className="soon-list">
              <li><Icon name="feed" size={16} /> Fil de la fac</li>
              <li><Icon name="sparkles" size={16} /> Clubs et événements</li>
              <li><Icon name="chat" size={16} /> Messages de classe</li>
            </ul>
          </section>
        </aside>
      </div>
    </main>
  );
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
