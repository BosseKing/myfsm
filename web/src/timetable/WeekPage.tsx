import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router";
import { ErrorAlert, Loading } from "../components/ui";
import { SessionRow, TimetableStatusMessage } from "./components";
import { addDays, formatDayNumber, formatWeekday, formatWeekRange, nowInTunis, toMinutes, useMyTimetable } from "./timetable";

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

  const now = nowInTunis();
  const stateOf = (date: string, start: string, end: string) =>
    date < now.date || (date === now.date && toMinutes(end) <= now.minutes) ? "past"
      : date === now.date && toMinutes(start) <= now.minutes ? "current" : undefined;

  const subtitle = [
    monday ? formatWeekRange(monday) : null,
    data?.week && data.status === "available" ? `Semaine ${data.week.parity}` : null,
    data?.group?.fullName,
  ].filter(Boolean).join(" · ");

  return (
    <main className="page page-wide">
      <header className="page-header week-head">
        <div>
          <p className="muted small">{subtitle || " "}</p>
          <h1>Semaine</h1>
        </div>
        <div className="actions">
          <button type="button" className="btn btn-secondary btn-small" disabled={!monday}
            onClick={() => monday && goTo(addDays(monday, -7))}>Précédente</button>
          {requested && <button type="button" className="btn btn-secondary btn-small" onClick={() => goTo(null)}>Aujourd'hui</button>}
          <button type="button" className="btn btn-secondary btn-small" disabled={!monday}
            onClick={() => monday && goTo(addDays(monday, 7))}>Suivante</button>
        </div>
      </header>

      {week.isPending ? <Loading label="Chargement…" /> : week.isError ? <ErrorAlert error={week.error} /> : data && data.status !== "available" ? (
        <TimetableStatusMessage data={data} onGoToWeek={goTo} />
      ) : data ? (
        <>
          <div className="day-tabs" role="tablist" aria-label="Jours">
            {data.days.map((d, i) => (
              <button key={d.date} type="button" role="tab" aria-selected={i === active}
                className={d.date === today ? "is-today" : undefined} onClick={() => showDay(i)}>
                <span>{formatWeekday(d.date)}</span>
                <b>{formatDayNumber(d.date)}</b>
              </button>
            ))}
          </div>

          <div className="week-days" ref={scroller} onScroll={onScroll}>
            {data.days.map((d) => (
              <section key={d.date} className={`week-day${d.date === today ? " is-today" : ""}`} aria-label={formatWeekday(d.date)}>
                <h2 className="week-day-title">{formatWeekday(d.date)} <span>{formatDayNumber(d.date)}</span></h2>
                {!d.inPeriod ? (
                  <p className="week-day-empty">Hors période</p>
                ) : d.sessions.length === 0 ? (
                  <p className="week-day-empty">Pas de cours</p>
                ) : (
                  <div className="session-list">
                    {d.sessions.map((s) => <SessionRow key={s.id} session={s} state={stateOf(d.date, s.start, s.end)} />)}
                  </div>
                )}
              </section>
            ))}
          </div>
        </>
      ) : null}
    </main>
  );
}
