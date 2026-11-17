import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router";
import { ErrorAlert, Loading } from "../components/ui";
import { SessionCard, TimetableStatusMessage } from "./components";
import { addDays, formatDayNumber, formatWeekday, formatWeekRange, nowInTunis, useMyTimetable } from "./timetable";

/**
 * Vue semaine. Mobile : un jour à la fois, on glisse pour changer de jour (défilement natif avec
 * accroche, sans bibliothèque) ; les onglets du haut suivent. Grand écran : les 6 jours côte à côte.
 */
export function WeekPage() {
  const [params, setParams] = useSearchParams();
  const requested = params.get("semaine");
  const week = useMyTimetable(requested);
  const data = week.data;
  const today = data?.week?.today ?? nowInTunis().date;
  const monday = data?.week?.monday;

  const goTo = (date: string | null) => setParams(date ? { semaine: date } : {}, { replace: true });

  const scroller = useRef<HTMLDivElement>(null);
  const [active, setActive] = useState(0);

  // À l'ouverture d'une semaine : se placer sur aujourd'hui (ou lundi).
  useEffect(() => {
    if (!data?.days.length) return;
    const index = Math.max(0, data.days.findIndex((d) => d.date === today));
    setActive(index);
    const el = scroller.current;
    if (el) el.scrollTo({ left: index * el.clientWidth, behavior: "instant" as ScrollBehavior });
  }, [data, today]);

  const onScroll = () => {
    const el = scroller.current;
    if (el && el.clientWidth > 0) setActive(Math.round(el.scrollLeft / el.clientWidth));
  };

  const showDay = (index: number) => {
    setActive(index);
    const el = scroller.current;
    if (el) el.scrollTo({ left: index * el.clientWidth, behavior: "smooth" });
  };

  return (
    <main className="page page-wide">
      <header className="week-head">
        <div>
          <h1>Ma semaine</h1>
          {data?.group && <p className="muted small">Classe {data.group.fullName}</p>}
        </div>
        <div className="week-nav">
          <button type="button" className="btn btn-secondary btn-small" aria-label="Semaine précédente"
            disabled={!monday} onClick={() => monday && goTo(addDays(monday, -7))}>‹</button>
          <div className="week-label">
            <strong>{monday ? formatWeekRange(monday) : "…"}</strong>
            {data?.week && data.status === "available" && <span className="week-badge">Semaine {data.week.parity}</span>}
          </div>
          <button type="button" className="btn btn-secondary btn-small" aria-label="Semaine suivante"
            disabled={!monday} onClick={() => monday && goTo(addDays(monday, 7))}>›</button>
          {requested && <button type="button" className="btn-link small" onClick={() => goTo(null)}>Cette semaine</button>}
        </div>
      </header>

      {week.isPending ? <Loading label="Chargement de la semaine…" /> : week.isError ? <ErrorAlert error={week.error} /> : data && data.status !== "available" ? (
        <TimetableStatusMessage data={data} onGoToWeek={goTo} />
      ) : data ? (
        <>
          <div className="day-tabs" role="tablist" aria-label="Jours">
            {data.days.map((d, i) => (
              <button key={d.date} type="button" role="tab" aria-selected={i === active}
                className={`${d.date === today ? "is-today" : ""}`} onClick={() => showDay(i)}>
                <span>{formatWeekday(d.date)}</span>
                <b>{formatDayNumber(d.date)}</b>
                <span className="day-dots" aria-label={`${d.sessions.length} cours`}>
                  {Array.from({ length: Math.min(d.sessions.length, 5) }, (_, k) => <i key={k} />)}
                </span>
              </button>
            ))}
          </div>

          <div className="week-days" ref={scroller} onScroll={onScroll}>
            {data.days.map((d) => (
              <section key={d.date} className={`week-day ${d.date === today ? "is-today" : ""}`} aria-label={formatWeekday(d.date)}>
                <h2 className="week-day-title">{formatWeekday(d.date)} {formatDayNumber(d.date)}</h2>
                {!d.inPeriod ? (
                  <p className="week-day-empty">Hors période de l'emploi du temps</p>
                ) : d.sessions.length === 0 ? (
                  <p className="week-day-empty">Pas de cours</p>
                ) : (
                  <div className="session-list">
                    {d.sessions.map((s) => <SessionCard key={s.id} session={s} />)}
                  </div>
                )}
              </section>
            ))}
          </div>
          <p className="muted small swipe-hint">Glisse vers la gauche ou la droite pour changer de jour.</p>
        </>
      ) : null}
    </main>
  );
}
