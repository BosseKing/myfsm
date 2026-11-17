import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router";
import { ErrorAlert, Loading } from "../components/ui";
import { Icon } from "../components/Icon";
import { kindKey, SessionRow, TimetableStatusMessage } from "./components";
import {
  addDays, formatDayNumber, formatWeekday, formatWeekRange, kindLabels, nowInTunis, toMinutes, useMyTimetable, type MyTimetable, type Session,
} from "./timetable";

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

  // Défilement déclenché par le code (placement initial, onglet touché) : on n'écoute pas ses événements.
  const programmatic = useRef(false);
  const scrollToDay = (index: number, behavior: ScrollBehavior) => {
    const el = scroller.current;
    if (!el) return;
    programmatic.current = true;
    el.scrollTo({ left: index * el.clientWidth, behavior });
    window.setTimeout(() => { programmatic.current = false; }, behavior === "smooth" ? 450 : 50);
  };

  // À l'ouverture d'une semaine (une seule fois par semaine, pas à chaque rafraîchissement) :
  // se placer sur aujourd'hui, sinon lundi. Après la mise en page, pour connaître la largeur.
  const days = data?.days;
  const weekKey = data?.week?.monday;
  useEffect(() => {
    if (!days?.length) return;
    const index = Math.max(0, days.findIndex((d) => d.date === today));
    setActive(index);
    const frame = requestAnimationFrame(() => scrollToDay(index, "instant" as ScrollBehavior));
    return () => cancelAnimationFrame(frame);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [weekKey, today]);

  const onScroll = () => {
    const el = scroller.current;
    if (!programmatic.current && el && el.clientWidth > 0) setActive(Math.round(el.scrollLeft / el.clientWidth));
  };

  const showDay = (index: number) => {
    setActive(index);
    scrollToDay(index, "smooth");
  };

  const now = nowInTunis();
  const stateOf = (date: string, start: string, end: string) =>
    date < now.date || (date === now.date && toMinutes(end) <= now.minutes) ? "past"
      : date === now.date && toMinutes(start) <= now.minutes ? "current" : undefined;

  return (
    <main className="page page-wide">
      <header className="week-head">
        <div>
          <p className="home-date">
            {data?.group?.fullName ?? "Emploi du temps"}
            {data?.week && data.status === "available" && <span className="week-chip">Semaine {data.week.parity}</span>}
          </p>
          <h1>{monday ? formatWeekRange(monday) : "Semaine"}</h1>
        </div>
        <div className="week-nav">
          <button type="button" className="icon-btn" aria-label="Semaine précédente" disabled={!monday}
            onClick={() => monday && goTo(addDays(monday, -7))}><Icon name="chevronLeft" /></button>
          <button type="button" className="btn btn-secondary btn-small" disabled={!requested} onClick={() => goTo(null)}>Aujourd'hui</button>
          <button type="button" className="icon-btn" aria-label="Semaine suivante" disabled={!monday}
            onClick={() => monday && goTo(addDays(monday, 7))}><Icon name="chevronRight" /></button>
        </div>
      </header>

      {week.isPending ? <Loading label="Chargement…" /> : week.isError ? <ErrorAlert error={week.error} /> : data && data.status !== "available" ? (
        <TimetableStatusMessage data={data} onGoToWeek={goTo} />
      ) : data ? (
        <>
          {/* Mobile : un jour à la fois */}
          <div className="week-mobile">
            <div className="day-tabs" role="tablist" aria-label="Jours">
              {data.days.map((d, i) => (
                <button key={d.date} type="button" role="tab" aria-selected={i === active}
                  className={d.date === today ? "is-today" : undefined} onClick={() => showDay(i)}>
                  <span>{formatWeekday(d.date)}</span>
                  <b>{formatDayNumber(d.date)}</b>
                  <i>{d.sessions.length > 0 ? `${d.sessions.length} cours` : "—"}</i>
                </button>
              ))}
            </div>

            <div className="week-days" ref={scroller} onScroll={onScroll}>
              {data.days.map((d) => (
                <section key={d.date} className="week-day" aria-label={formatWeekday(d.date)}>
                  {!d.inPeriod ? (
                    <p className="week-day-empty">Hors période de l'emploi du temps</p>
                  ) : d.sessions.length === 0 ? (
                    <p className="week-day-empty">Pas de cours ce jour-là</p>
                  ) : (
                    <div className="session-list">
                      {d.sessions.map((s) => <SessionRow key={s.id} session={s} state={stateOf(d.date, s.start, s.end)} />)}
                    </div>
                  )}
                </section>
              ))}
            </div>
          </div>

          {/* Ordinateur : grille horaire (créneaux en lignes, jours en colonnes) */}
          <WeekGrid data={data} today={today} stateOf={stateOf} />
          <Legend />
        </>
      ) : null}
    </main>
  );
}

function WeekGrid({ data, today, stateOf }: {
  data: MyTimetable;
  today: string;
  stateOf: (date: string, start: string, end: string) => "past" | "current" | undefined;
}) {
  const rowOf = (period: number) => Math.max(0, data.periods.findIndex((p) => p.number === period)) + 2;
  return (
    <div className="week-grid" style={{ gridTemplateRows: `auto repeat(${data.periods.length}, minmax(104px, auto))` }}>
      <div className="wg-corner" />
      {data.days.map((d, i) => (
        <div key={d.date} className={`wg-day${d.date === today ? " is-today" : ""}`} style={{ gridColumn: i + 2 }}>
          <span>{formatWeekday(d.date)}</span> <b>{formatDayNumber(d.date)}</b>
        </div>
      ))}
      {data.periods.map((p, i) => (
        <div key={p.number} className="wg-period" style={{ gridRow: i + 2 }}>
          <time>{p.start}</time><time>{p.end}</time>
        </div>
      ))}
      {data.periods.map((p, i) => data.days.map((d, j) => (
        <div key={`${p.number}-${d.date}`} className={`wg-cell${d.inPeriod ? "" : " is-off"}`} style={{ gridRow: i + 2, gridColumn: j + 2 }} />
      )))}
      {data.days.flatMap((d, j) => groupByStart(d.sessions).map((group) => (
        <div key={`${d.date}-${group[0]!.id}`} className="wg-slot"
          style={{ gridColumn: j + 2, gridRow: `${rowOf(group[0]!.startPeriod)} / ${rowOf(Math.max(...group.map((s) => s.endPeriod))) + 1}` }}>
          {group.map((s) => {
            const state = stateOf(d.date, s.start, s.end);
            return (
              <article key={s.id} className={`wg-event kind-bg-${kindKey(s.kind)}${state ? ` is-${state}` : ""}`}>
                <p className="wg-time">{s.start} – {s.end}</p>
                <h3>{s.subject}</h3>
                <p className="wg-meta">{[s.rooms.join(", "), s.kind ? kindLabels[s.kind] ?? s.kind : null].filter(Boolean).join(" · ")}</p>
                {(s.subgroup || s.weeks !== "All") && <p className="wg-meta">{[s.subgroup, s.weeks !== "All" ? `Semaine ${s.weeks}` : null].filter(Boolean).join(" · ")}</p>}
              </article>
            );
          })}
        </div>
      )))}
    </div>
  );
}

/** Séances qui commencent au même créneau (sous-groupes) : affichées côte à côte. */
function groupByStart(sessions: Session[]) {
  const groups = new Map<number, Session[]>();
  for (const s of sessions) groups.set(s.startPeriod, [...(groups.get(s.startPeriod) ?? []), s]);
  return [...groups.values()];
}

function Legend() {
  return (
    <p className="legend">
      <span><i className="kind-dot kind-cr" /> Cours</span>
      <span><i className="kind-dot kind-td" /> TD</span>
      <span><i className="kind-dot kind-tp" /> TP</span>
      <span><i className="kind-dot kind-other" /> Autre (langues, soft skills…)</span>
    </p>
  );
}
