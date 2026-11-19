import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import { useSearchParams } from "react-router";
import { Skeleton } from "../components/Feedback";
import { Icon, type IconName } from "../components/Icon";
import { ErrorAlert } from "../components/ui";
import { KindPill, SessionCard, TimetableStatusMessage, type SessionState } from "./components";
import { RoomLinksContext, useRoomsEnabled } from "./rooms";
import { TimetableTabs } from "./RoomsPages";
import {
  addDays, formatDayMonth, formatDayNumber, formatDelay, formatLongDay, formatWeekday, formatWeekRange, toMinutes,
  useMyTimetable, useNowTick, type Day, type MyTimetable, type Session,
} from "./timetable";

// ======================= Choix de la vue (mémorisé sur l'appareil) =======================

type View = "jour" | "colonnes" | "lignes" | "liste";
const VIEWS: [View, IconName, string, string][] = [
  ["jour", "day", "Jour", "Un jour à la fois, avec les pauses"],
  ["colonnes", "columns", "Colonnes", "Jours en colonnes, créneaux en lignes"],
  ["lignes", "rows", "Lignes", "Jours en lignes, créneaux en colonnes"],
  ["liste", "list", "Liste", "Toute la semaine en liste"],
];
const VIEW_KEY = "myfsm-tt-view";
const viewListeners = new Set<() => void>();
let storedView: View | null = (() => {
  try { const v = localStorage.getItem(VIEW_KEY); return VIEWS.some(([k]) => k === v) ? (v as View) : null; } catch { return null; }
})();

function useView(): [View, (v: View) => void] {
  const stored = useSyncExternalStore((l) => { viewListeners.add(l); return () => viewListeners.delete(l); }, () => storedView);
  const wide = useSyncExternalStore(
    (l) => { const m = matchMedia("(min-width: 960px)"); m.addEventListener("change", l); return () => m.removeEventListener("change", l); },
    () => matchMedia("(min-width: 960px)").matches,
  );
  const set = (v: View) => {
    storedView = v;
    try { localStorage.setItem(VIEW_KEY, v); } catch { /* choix valable pour la session */ }
    viewListeners.forEach((l) => l());
  };
  return [stored ?? (wide ? "colonnes" : "jour"), set];
}

// ======================= Page =======================

/**
 * Emploi du temps de la semaine, en 4 vues au choix :
 * Jour (agenda avec pauses et heure actuelle), Colonnes (jours en colonnes), Lignes (jours en lignes), Liste.
 * Cartes uniformes : seule la pastille du type (Cours, TD, TP) est en couleur.
 */
export function WeekPage() {
  const [params, setParams] = useSearchParams();
  const requested = params.get("semaine");
  const week = useMyTimetable(requested);
  const data = week.data;
  const now = useNowTick();
  const today = data?.week?.today ?? now.date;
  const monday = data?.week?.monday;
  const [view, setView] = useView();
  const goTo = (date: string | null) => setParams(date ? { semaine: date } : {}, { replace: true });

  const stateOf = (date: string, s: Session): SessionState =>
    date < now.date || (date === now.date && toMinutes(s.end) <= now.minutes) ? "past"
      : date === now.date && toMinutes(s.start) <= now.minutes ? "current" : undefined;

  const available = data?.status === "available";
  const roomsEnabled = useRoomsEnabled();
  const head = useRef<HTMLElement>(null);
  const [headHeight, setHeadHeight] = useState(0);
  useEffect(() => {
    const el = head.current;
    if (!el) return;
    const observer = new ResizeObserver(() => setHeadHeight(el.offsetHeight));
    observer.observe(el);
    return () => observer.disconnect();
  }, []);
  return (
    <RoomLinksContext.Provider value={roomsEnabled}>
    <main className="page page-wide page-week" style={{ "--tt-head-h": `${headHeight}px` } as React.CSSProperties}>
      {roomsEnabled && <TimetableTabs />}
      <header className="tt-head" ref={head}>
        <div className="tt-head-title">
          <p className="tt-head-sub">
            <span>{data?.group?.fullName ?? "Emploi du temps"}</span>
            {data?.week && available && <span className="week-chip">Semaine {data.week.parity}</span>}
          </p>
          <h1>{monday ? formatWeekRange(monday) : "Emploi du temps"}</h1>
        </div>
        <div className="tt-tools">
          {(week.isPending || available) && (
            <div className="segmented tt-views" role="group" aria-label="Affichage">
              {VIEWS.map(([key, icon, label, hint]) => (
                <button key={key} type="button" aria-pressed={view === key} title={hint} onClick={() => setView(key)}>
                  <Icon name={icon} size={16} /> <span>{label}</span>
                </button>
              ))}
            </div>
          )}
          <div className="tt-nav">
            <button type="button" className="icon-btn" aria-label="Semaine précédente" disabled={!monday}
              onClick={() => monday && goTo(addDays(monday, -7))}><Icon name="chevronLeft" /></button>
            <button type="button" className="btn btn-secondary btn-small" disabled={!requested} onClick={() => goTo(null)}>Aujourd'hui</button>
            <button type="button" className="icon-btn" aria-label="Semaine suivante" disabled={!monday}
              onClick={() => monday && goTo(addDays(monday, 7))}><Icon name="chevronRight" /></button>
          </div>
        </div>
      </header>

      {week.isPending ? <TimetableSkeleton /> : week.isError ? <ErrorAlert error={week.error} /> : data && !available ? (
        <TimetableStatusMessage data={data} onGoToWeek={goTo} />
      ) : data ? (
        <>
          {view === "jour" && <DayView data={data} today={today} now={now} stateOf={stateOf} />}
          {view === "colonnes" && <GridView data={data} today={today} stateOf={stateOf} orientation="columns" />}
          {view === "lignes" && <GridView data={data} today={today} stateOf={stateOf} orientation="rows" />}
          {view === "liste" && <ListView data={data} today={today} stateOf={stateOf} />}
          {(view === "jour" || view === "liste") && <Legend />}
        </>
      ) : null}
    </main>
    </RoomLinksContext.Provider>
  );
}

type StateOf = (date: string, s: Session) => SessionState;

// ======================= Vue Jour (agenda) =======================

function DayView({ data, today, now, stateOf }: { data: MyTimetable; today: string; now: { date: string; minutes: number }; stateOf: StateOf }) {
  const initial = Math.max(0, data.days.findIndex((d) => d.date === today));
  const [index, setIndex] = useState(initial);
  const weekKey = data.week?.monday;
  useEffect(() => setIndex(Math.max(0, data.days.findIndex((d) => d.date === today))), [weekKey, today]); // eslint-disable-line react-hooks/exhaustive-deps

  const day = data.days[index] ?? data.days[0];
  // Glisser à gauche / à droite pour changer de jour (mobile).
  const touch = useRef<{ x: number; y: number } | null>(null);
  const onTouchEnd = (e: React.TouchEvent) => {
    const start = touch.current;
    touch.current = null;
    if (!start) return;
    const dx = e.changedTouches[0]!.clientX - start.x;
    const dy = e.changedTouches[0]!.clientY - start.y;
    if (Math.abs(dx) > 60 && Math.abs(dx) > Math.abs(dy) * 1.5) setIndex((i) => Math.min(data.days.length - 1, Math.max(0, i + (dx < 0 ? 1 : -1))));
  };
  if (!day) return null;

  return (
    <div className="tt-day-view">
      <div className="tt-strip" role="tablist" aria-label="Jours">
        {data.days.map((d, i) => (
          <button key={d.date} type="button" role="tab" aria-selected={i === index}
            className={d.date === today ? "is-today" : undefined} onClick={() => setIndex(i)}>
            <span>{formatWeekday(d.date)}</span>
            <b>{formatDayNumber(d.date)}</b>
            <i aria-label={`${d.sessions.length} cours`}>{d.inPeriod ? dots(d.sessions.length) : "–"}</i>
          </button>
        ))}
      </div>

      <section className="tt-day" aria-label={formatLongDay(day.date)}
        onTouchStart={(e) => { touch.current = { x: e.touches[0]!.clientX, y: e.touches[0]!.clientY }; }} onTouchEnd={onTouchEnd}>
        <header className="tt-day-head">
          <h2>{formatLongDay(day.date)}</h2>
          {day.sessions.length > 0 && (
            <p className="muted small">{day.sessions.length} cours · {day.sessions[0]!.start} – {day.sessions[day.sessions.length - 1]!.end}</p>
          )}
        </header>
        {day.closure ? (
          <EmptyDay title={day.closure} text={`Pas de cours ce jour-là. ${nextAfter(data, day.date)}`} />
        ) : !day.inPeriod ? (
          <EmptyDay title="Hors période de l'emploi du temps" text="Examens ou vacances : aucun cours publié pour ce jour." />
        ) : day.sessions.length === 0 ? (
          <EmptyDay title="Pas de cours" text={nextAfter(data, day.date)} />
        ) : (
          <Agenda day={day} periods={data.periods} isToday={day.date === now.date} nowMinutes={now.minutes} stateOf={stateOf} />
        )}
      </section>
    </div>
  );
}

const dots = (n: number) => n === 0 ? "–" : "•".repeat(Math.min(n, 5));

/**
 * Journée créneau par créneau : chaque cours, et chaque créneau sans cours avec ses heures (« Pas de cours »),
 * plus la ligne de l'heure actuelle.
 */
function Agenda({ day, periods, isToday, nowMinutes, stateOf }: {
  day: Day; periods: MyTimetable["periods"]; isToday: boolean; nowMinutes: number; stateOf: StateOf;
}) {
  const groups = groupByStart(day.sessions);
  const byStart = new Map(groups.map((g) => [g[0]!.startPeriod, g]));
  const items: React.ReactNode[] = [];
  let nowShown = !isToday;
  const nowLine = <div key="now" className="tt-now" role="note"><span>{minutesToTime(nowMinutes)}</span><i /></div>;
  let coveredUntil = 0; // dernier créneau occupé par un cours sur plusieurs créneaux
  for (const p of periods) {
    if (p.number <= coveredUntil) continue;
    const group = byStart.get(p.number);
    const start = toMinutes(p.start);
    const end = group ? Math.max(...group.map((x) => toMinutes(x.end))) : toMinutes(p.end);
    if (!nowShown && nowMinutes < start) { items.push(nowLine); nowShown = true; }
    if (group) {
      coveredUntil = Math.max(...group.map((x) => x.endPeriod));
      items.push(
        <div key={group[0]!.id} className="tt-slot">
          <div className="tt-slot-time"><time>{group[0]!.start}</time><time>{minutesToTime(end)}</time></div>
          <div className="tt-slot-cards">
            {group.map((x) => {
              const state = stateOf(day.date, x);
              const left = toMinutes(x.end) - nowMinutes;
              const progress = state === "current" ? (nowMinutes - toMinutes(x.start)) / (toMinutes(x.end) - toMinutes(x.start)) : undefined;
              return <SessionCard key={x.id} session={x} state={state} note={state === "current" ? `En cours · fin dans ${formatDelay(left)}` : undefined} progress={progress} />;
            })}
          </div>
        </div>,
      );
    } else {
      const past = isToday ? end <= nowMinutes : false;
      items.push(
        <div key={`free-${p.number}`} className={`tt-slot is-free${past ? " is-past" : ""}`}>
          <div className="tt-slot-time"><time>{p.start}</time><time>{p.end}</time></div>
          <div className="tt-free">Pas de cours</div>
        </div>,
      );
    }
    if (!nowShown && nowMinutes >= start && nowMinutes < end) nowShown = true; // le créneau en cours porte l'indication
  }
  if (!nowShown) items.push(nowLine);
  return <div className="tt-agenda">{items}</div>;
}

function EmptyDay({ title, text }: { title: string; text: string | null }) {
  return (
    <div className="tt-empty-day">
      <span className="i-avatar" style={{ width: 48, height: 48 }}><Icon name="calendar" size={24} /></span>
      <strong>{title}</strong>
      {text && <p className="muted small">{text}</p>}
    </div>
  );
}

/** « Prochain cours : mardi 17 nov à 08:30, Circuits électriques. » */
function nextAfter(data: MyTimetable, date: string) {
  for (const d of data.days) {
    if (d.date > date && d.sessions.length > 0) {
      const s = d.sessions[0]!;
      return `Prochain cours : ${formatWeekday(d.date).toLowerCase()} ${formatDayMonth(d.date)} à ${s.start}, ${s.subject}.`;
    }
  }
  return "Aucun autre cours cette semaine.";
}

const minutesToTime = (m: number) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;

// ======================= Vues grille (colonnes / lignes) =======================

function GridView({ data, today, stateOf, orientation }: { data: MyTimetable; today: string; stateOf: StateOf; orientation: "columns" | "rows" }) {
  const periodIndex = (n: number) => Math.max(0, data.periods.findIndex((p) => p.number === n));
  const cols = orientation === "columns";
  // Colonnes : jours en colonnes (axe 2), créneaux en lignes (axe 1). Lignes : l'inverse.
  const style = cols
    ? { gridTemplateColumns: `64px repeat(${data.days.length}, minmax(124px, 1fr))`, gridTemplateRows: `auto repeat(${data.periods.length}, minmax(var(--tt-row-min), 1fr))` }
    : { gridTemplateColumns: `84px repeat(${data.periods.length}, minmax(140px, 1fr))`, gridTemplateRows: `auto repeat(${data.days.length}, minmax(var(--tt-row-min), 1fr))` };
  const place = (dayIdx: number, from: number, to: number) => cols
    ? { gridColumn: dayIdx + 2, gridRow: `${from + 2} / ${to + 3}` }
    : { gridRow: dayIdx + 2, gridColumn: `${from + 2} / ${to + 3}` };

  return (
    <div className="tt-scroll">
      <Legend />
      <div className={`tt-grid tt-grid-${orientation}`} style={style}>
        <div className="tt-corner" />
        {data.days.map((d, i) => (
          <div key={d.date} title={d.closure ?? undefined} className={`tt-dayhead${d.date === today ? " is-today" : ""}${d.inPeriod ? "" : " is-off"}`}
            style={cols ? { gridColumn: i + 2, gridRow: 1 } : { gridRow: i + 2, gridColumn: 1 }}>
            <span>{formatWeekday(d.date)}</span> <b>{formatDayNumber(d.date)}</b>
          </div>
        ))}
        {data.periods.map((p, i) => (
          <div key={p.number} className="tt-periodhead" style={cols ? { gridRow: i + 2, gridColumn: 1 } : { gridColumn: i + 2, gridRow: 1 }}>
            <time>{p.start}</time><time>{p.end}</time>
          </div>
        ))}
        {/* Quadrillage : une case par créneau et par jour (lignes et colonnes de séparation) */}
        {data.days.flatMap((d, j) => data.periods.map((p, i) => (
          <div key={`line-${d.date}-${p.number}`} aria-hidden
            className={`tt-line${d.date === today ? " is-today" : ""}${d.inPeriod ? "" : " is-off"}${i === data.periods.length - 1 ? " is-last-period" : ""}${j === data.days.length - 1 ? " is-last-day" : ""}`}
            style={cols ? { gridColumn: j + 2, gridRow: i + 2 } : { gridRow: j + 2, gridColumn: i + 2 }} />
        )))}
        {data.days.flatMap((d, j) => groupByStart(d.sessions).map((group) => (
          <div key={`${d.date}-${group[0]!.id}`} className="tt-cell"
            style={place(j, periodIndex(group[0]!.startPeriod), periodIndex(Math.max(...group.map((s) => s.endPeriod))))}>
            {group.map((s) => <SessionCard key={s.id} session={s} state={stateOf(d.date, s)} compact />)}
          </div>
        )))}
      </div>
    </div>
  );
}

// ======================= Vue Liste =======================

function ListView({ data, today, stateOf }: { data: MyTimetable; today: string; stateOf: StateOf }) {
  return (
    <div className="tt-list">
      {data.days.map((d) => (
        <section key={d.date} className={`tt-list-day${d.date === today ? " is-today" : ""}`} aria-label={formatLongDay(d.date)}>
          <h2>
            <span>{formatLongDay(d.date)}</span>
            {d.date === today && <span className="badge badge-primary">Aujourd'hui</span>}
            <span className="muted small">{d.closure ?? (!d.inPeriod ? "Hors période" : d.sessions.length === 0 ? "Pas de cours" : `${d.sessions.length} cours`)}</span>
          </h2>
          {d.inPeriod && d.sessions.length > 0 && (
            <ul>
              {d.sessions.map((s) => {
                const state = stateOf(d.date, s);
                return (
                  <li key={s.id} className={state ? `is-${state}` : undefined}>
                    <span className="tt-list-time"><time>{s.start}</time><time>{s.end}</time></span>
                    <span className="tt-list-main">
                      <strong>{s.subject}</strong>
                      <span className="muted small">{[s.rooms.join(", ") || "Salle non indiquée", s.teachers.join(", "), s.subgroup, s.weeks !== "All" ? `Semaine ${s.weeks}` : null].filter(Boolean).join(" · ")}</span>
                    </span>
                    <KindPill kind={s.kind} />
                  </li>
                );
              })}
            </ul>
          )}
        </section>
      ))}
    </div>
  );
}

// ======================= Commun =======================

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

function TimetableSkeleton() {
  return (
    <div className="tt-skeleton" role="status" aria-label="Chargement de l'emploi du temps">
      <div className="tt-strip">{Array.from({ length: 6 }, (_, i) => <Skeleton key={i} height={64} radius={14} />)}</div>
      {Array.from({ length: 3 }, (_, i) => (
        <div key={i} className="tt-slot">
          <div className="tt-slot-time"><Skeleton width={44} /><Skeleton width={36} height={12} /></div>
          <div className="sk-card"><Skeleton width="60%" height={16} /><Skeleton width="40%" height={12} /></div>
        </div>
      ))}
    </div>
  );
}
