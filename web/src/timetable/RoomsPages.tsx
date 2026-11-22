import "./rooms.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { Link, NavLink, useParams, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { useMe } from "../auth/useMe";
import { EmptyState, Skeleton, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { BackLink } from "../components/Social";
import { Button, ErrorAlert } from "../components/ui";
import { formatDateTime } from "../format";
import { KindPill } from "./components";
import {
  floorLabel, ROOM_TYPES, roomMeta, roomPath, roomTypeLabel, statusMessage, useRoomFilters,
  roomKey, type FavoriteRoom, type FreeRoom, type RoomDto, type RoomType,
} from "./rooms";
import { addDays, formatDayMonth, formatLongDay, formatWeekday, formatWeekRange } from "./timetable";

/** Sous-onglets de l'onglet Emploi du temps : sur mobile seulement (sur ordinateur, « Salles » est un onglet à part). */
export function TimetableTabs() {
  const user = useMe();
  if (user.role === "Enseignant") return null; // pas d’emploi du temps de classe : « Salles » est dans le menu
  return (
    <nav className="sub-tabs tt-subtabs" aria-label="Emploi du temps">
      <NavLink to="/emploi-du-temps" end>Ma semaine</NavLink>
      <NavLink to="/salles">Salles</NavLink>
    </nav>
  );
}

type Mode = "maintenant" | "chercher";

/** Salles libres : maintenant (heure de la faculté) ou pour un créneau à venir. */
export function RoomsPage() {
  const [params, setParams] = useSearchParams();
  const mode = (params.get("mode") as Mode | null) ?? "maintenant";
  const filters = useRoomFilters();
  if (filters.isError) {
    return <main className="page"><TimetableTabs /><EmptyState icon="pin" title="Salles libres bientôt disponibles">Cette fonctionnalité n'est pas encore activée.</EmptyState></main>;
  }
  return (
    <main className="page page-rooms">
      <TimetableTabs />
      <header className="rooms-head">
        <div>
          <h1>Salles libres</h1>
          <p className="muted small">Selon l'emploi du temps officiel{filters.data?.syncedAt ? ` · synchronisé le ${formatDateTime(filters.data.syncedAt)}` : ""}</p>
        </div>
        <div className="segmented" role="group" aria-label="Mode">
          <button type="button" aria-pressed={mode === "maintenant"} onClick={() => setParams({}, { replace: true })}><Icon name="clock" size={16} /> Maintenant</button>
          <button type="button" aria-pressed={mode === "chercher"} onClick={() => setParams({ mode: "chercher" }, { replace: true })}><Icon name="search" size={16} /> Chercher un créneau</button>
        </div>
      </header>
      <RoomFinder rooms={filters.data?.rooms ?? []} />
      {mode === "maintenant" ? <NowView /> : <SearchView />}
    </main>
  );
}

/** « Trouver une salle » : recherche par nom dans le catalogue (sans accents, « inf 301 » trouve « INF.301 »). */
function RoomFinder({ rooms }: { rooms: RoomDto[] }) {
  const [q, setQ] = useState("");
  const needle = roomKey(q);
  const found = needle ? rooms.filter((r) => r.key.includes(needle) || roomKey(r.name).includes(needle)).slice(0, 8) : [];
  return (
    <div className="room-finder">
      <label className="room-finder-field">
        <Icon name="search" size={18} />
        <input type="search" value={q} onChange={(e) => setQ(e.target.value)} placeholder="Trouver une salle (ex. 201, A-1, INF)" aria-label="Trouver une salle" />
      </label>
      {needle && (found.length === 0
        ? <p className="muted small room-finder-empty">Aucune salle ne correspond à « {q.trim()} ».</p>
        : <ul className="row-list room-finder-list">{found.map((r) => (
            <li key={r.key} className="row-item">
              <Link to={roomPath(r.key, true)} className="room-row-main">
                <span className="i-avatar" style={{ width: 36, height: 36 }}><Icon name="door" size={18} /></span>
                <span className="row-main"><span className="row-title"><strong>{r.name}</strong></span><span className="row-sub">{roomMeta(r)}</span></span>
                <Icon name="chevronRight" size={18} />
              </Link>
            </li>))}
          </ul>)}
    </div>
  );
}

// ======================= Maintenant =======================

function NowView() {
  const now = useQuery({ queryKey: ["rooms", "now"], queryFn: () => call(api.GET("/api/rooms/now")), refetchInterval: 60_000 });
  const [building, setBuilding] = useState<string | null>(null);
  const [type, setType] = useState<RoomType | null>(null);
  if (now.isPending) return <SkeletonRows count={6} />;
  if (now.isError) return <ErrorAlert error={now.error} />;
  const d = now.data;
  const message = statusMessage(d.status, d.period?.start, d.closureLabel);
  if (message) {
    return <EmptyState icon={d.status === "Closed" ? "calendar" : "clock"} title={message.title}>{message.text}</EmptyState>;
  }

  const buildings = [...new Set(d.rooms.map((r) => r.room.building).filter((b): b is string => !!b))].sort((a, b) => a.localeCompare(b, "fr"));
  const shown = d.rooms.filter((r) => (!building || r.room.building === building) && (!type || r.room.type === type));
  return (
    <div className="rooms-now">
      <p className="rooms-slot">
        <span className="live-dot" aria-hidden /> {formatLongDay(d.date)} · {d.time} · créneau <strong>{d.period!.start} – {d.period!.end}</strong>
      </p>

      {d.favorites.length > 0 && (
        <section aria-label="Mes salles">
          <h2 className="rooms-title">Mes salles</h2>
          <div className="fav-grid">{d.favorites.map((f) => <FavoriteCard key={f.room.key} f={f} />)}</div>
        </section>
      )}

      <section aria-label="Salles libres">
        <h2 className="rooms-title">{d.rooms.length} salle{d.rooms.length > 1 ? "s" : ""} libre{d.rooms.length > 1 ? "s" : ""} maintenant</h2>
        <div className="chips chips-scroll" role="group" aria-label="Bâtiment">
          <button type="button" className="chip" aria-pressed={building === null} onClick={() => setBuilding(null)}>Tous les bâtiments</button>
          {buildings.map((b) => <button key={b} type="button" className="chip" aria-pressed={building === b} onClick={() => setBuilding(b)}>{b}</button>)}
        </div>
        <div className="chips" role="group" aria-label="Type">
          <button type="button" className="chip" aria-pressed={type === null} onClick={() => setType(null)}>Tous les types</button>
          {ROOM_TYPES.map(([k, l]) => <button key={k} type="button" className="chip" aria-pressed={type === k} onClick={() => setType(k)}>{l}</button>)}
        </div>
        {shown.length === 0
          ? <EmptyState icon="pin" title="Aucune salle libre avec ces filtres">Essaie un autre bâtiment ou type.</EmptyState>
          : <ul className="row-list">{shown.map((r) => <FreeRoomRow key={r.room.key} r={r} />)}</ul>}
      </section>
    </div>
  );
}

function FavoriteCard({ f }: { f: FavoriteRoom }) {
  return (
    <Link to={roomPath(f.room.key, true)} className={`fav-card${f.free ? " is-free" : " is-busy"}`}>
      <span className="fav-name"><Icon name="pin" size={16} /> {f.room.name}</span>
      <strong>{f.free ? "Libre" : "Occupée"}</strong>
      <span className="muted small">{f.free ? (f.until ? `jusqu'à ${f.until}` : "jusqu'à la fin de la journée") : `${f.subject ? `${f.subject} · ` : ""}jusqu'à ${f.until}`}</span>
    </Link>
  );
}

function FreeRoomRow({ r }: { r: FreeRoom }) {
  return (
    <li className="row-item room-row">
      <Link to={roomPath(r.room.key, true)} className="room-row-main">
        <span className="i-avatar" style={{ width: 40, height: 40 }}><Icon name={r.room.type === "Amphi" ? "users" : r.room.type === "Labo" ? "monitor" : "door"} size={18} /></span>
        <span className="row-main">
          <span className="row-title"><strong>{r.room.name}</strong>
            {r.isFavorite && <span className="badge badge-primary">Épinglée</span>}
            {r.reportCount > 0 && <span className="badge badge-warning">Signalée occupée ({r.reportCount})</span>}
          </span>
          <span className="row-sub">{roomMeta(r.room)}</span>
        </span>
      </Link>
      <span className="room-until">
        <strong>{r.freeUntil ? `jusqu'à ${r.freeUntil}` : "toute la journée"}</strong>
        <span className="muted small">libre</span>
      </span>
    </li>
  );
}

// ======================= Chercher un créneau =======================

function SearchView() {
  const filters = useRoomFilters();
  const data = filters.data;
  const [date, setDate] = useState<string | null>(null);
  const [range, setRange] = useState<[number, number] | null>(null);
  const [building, setBuilding] = useState("");
  const [type, setType] = useState<RoomType | null>(null);
  const [minCapacity, setMinCapacity] = useState("");
  const day = date ?? data?.today ?? "";
  const periods = data?.periods ?? [];
  const sel = range ?? (periods[0] ? [periods[0].number, periods[0].number] as [number, number] : null);

  const search = useQuery({
    queryKey: ["rooms", "search", day, sel, building, type, minCapacity],
    queryFn: () => call(api.GET("/api/rooms/search", {
      params: { query: { date: day, from: sel![0], to: sel![1], building: building || undefined, type: type ?? undefined, minCapacity: minCapacity ? Number(minCapacity) : undefined } },
    })),
    enabled: !!day && !!sel,
  });

  // Créneaux consécutifs : un clic choisit un créneau, un second clic étend jusqu'à lui.
  const pick = (n: number) => {
    if (!sel || sel[0] !== sel[1]) return setRange([n, n]);
    setRange([Math.min(sel[0], n), Math.max(sel[0], n)]);
  };

  if (filters.isPending) return <Skeleton height={200} radius={18} />;
  return (
    <div className="rooms-search">
      <section className="info-card rooms-form" aria-label="Créneau">
        <div className="rooms-form-row">
          <label className="field"><span>Jour</span>
            <input type="date" value={day} min={data?.validFrom ?? undefined} max={data?.validTo ?? undefined} onChange={(e) => setDate(e.target.value)} />
          </label>
          <label className="field"><span>Bâtiment</span>
            <select value={building} onChange={(e) => setBuilding(e.target.value)}>
              <option value="">Tous</option>
              {(data?.buildings ?? []).map((b) => <option key={b} value={b}>{b}</option>)}
            </select>
          </label>
          <label className="field"><span>Places (au moins)</span>
            <input type="number" inputMode="numeric" min={0} value={minCapacity} placeholder="Ex. : 30" onChange={(e) => setMinCapacity(e.target.value)} />
          </label>
        </div>
        <div className="field">
          <span className="small"><strong>Créneaux</strong> · touche un créneau, puis un autre pour en prendre plusieurs à la suite</span>
          <div className="period-chips" role="group" aria-label="Créneaux">
            {periods.map((p) => (
              <button key={p.number} type="button" className="chip" aria-pressed={!!sel && p.number >= sel[0] && p.number <= sel[1]} onClick={() => pick(p.number)}>
                {p.start} – {p.end}
              </button>
            ))}
          </div>
        </div>
        <div className="chips" role="group" aria-label="Type">
          <button type="button" className="chip" aria-pressed={type === null} onClick={() => setType(null)}>Tous les types</button>
          {ROOM_TYPES.map(([k, l]) => <button key={k} type="button" className="chip" aria-pressed={type === k} onClick={() => setType(k)}>{l}</button>)}
        </div>
      </section>

      {search.isPending ? <SkeletonRows count={5} /> : search.isError ? <ErrorAlert error={search.error} /> : (() => {
        const s = search.data;
        const message = s.status !== "Open" ? statusMessage(s.status, null, s.closureLabel) : null;
        if (message) return <EmptyState icon="calendar" title={message.title}>{message.text}</EmptyState>;
        return (
          <section aria-label="Résultats">
            <h2 className="rooms-title">
              {s.rooms.length} salle{s.rooms.length > 1 ? "s" : ""} libre{s.rooms.length > 1 ? "s" : ""} · {formatWeekday(s.date)} {formatDayMonth(s.date)}, {s.periods[0]?.start} – {s.periods[s.periods.length - 1]?.end}
            </h2>
            {s.rooms.length === 0 ? <EmptyState icon="pin" title="Aucune salle libre">Essaie un autre créneau ou moins de filtres.</EmptyState>
              : <ul className="row-list">{s.rooms.map((r) => <FreeRoomRow key={r.room.key} r={r} />)}</ul>}
          </section>
        );
      })()}
    </div>
  );
}

// ======================= Détail d'une salle =======================

export function RoomPage() {
  const { key = "" } = useParams();
  const user = useMe();
  const queryClient = useQueryClient();
  const [week, setWeek] = useState<string | null>(null);
  const detail = useQuery({ queryKey: ["rooms", "detail", key, week], queryFn: () => call(api.GET("/api/rooms/{key}", { params: { path: { key }, query: { week: week ?? undefined } } })), retry: false });
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["rooms"] });
  const favorite = useMutation({
    mutationFn: (on: boolean) => on ? call(api.PUT("/api/rooms/{key}/favorite", { params: { path: { key } } })) : call(api.DELETE("/api/rooms/{key}/favorite", { params: { path: { key } } })),
    onSuccess: (_, on) => { refresh(); toast(on ? "Salle épinglée : elle apparaît en haut de « Salles libres »." : "Salle retirée de tes salles."); },
  });
  const report = useMutation({
    mutationFn: () => call(api.POST("/api/rooms/{key}/report", { params: { path: { key } } })),
    onSuccess: () => { refresh(); toast("Merci : la salle est signalée occupée jusqu'à la fin du créneau."); },
  });
  const cancel = useMutation({
    mutationFn: () => call(api.DELETE("/api/rooms/{key}/report", { params: { path: { key } } })),
    onSuccess: () => { refresh(); toast("Signalement retiré."); },
  });

  const days = useMemo(() => detail.data?.days ?? [], [detail.data]);
  if (detail.isPending) return <main className="page page-rooms"><BackLink to="/salles">Salles libres</BackLink><SkeletonRows count={4} /></main>;
  if (detail.isError) return <main className="page"><BackLink to="/salles">Salles libres</BackLink><ErrorAlert error={detail.error} /></main>;
  const d = detail.data;
  const n = d.now;
  const verified = user.role !== "Etudiant" && user.role !== "Delegue" ? true : user.isVerified;

  return (
    <main className="page page-rooms">
      <BackLink to="/salles">Salles libres</BackLink>
      <section className="room-head">
        <span className="i-avatar" style={{ width: 56, height: 56 }}><Icon name={d.room.type === "Amphi" ? "users" : d.room.type === "Labo" ? "monitor" : "pin"} size={26} /></span>
        <div className="room-head-main">
          <h1>{d.room.name}</h1>
          <p className="muted">{[d.room.building, roomTypeLabel(d.room.type), floorLabel(d.room.floor)].filter(Boolean).join(" · ")}{d.room.capacity ? ` · ${d.room.capacity} places` : ""}</p>
        </div>
        <Button variant={d.isFavorite ? "secondary" : "primary"} size="small" loading={favorite.isPending} onClick={() => favorite.mutate(!d.isFavorite)}>
          <Icon name="pin" size={16} /> {d.isFavorite ? "Épinglée" : "Épingler"}
        </Button>
      </section>

      {n.status === "Open" && n.period && (
        <section className={`room-now${n.freeNow ? " is-free" : " is-busy"}`} aria-label="Maintenant">
          <div>
            <strong>{n.freeNow ? "Libre maintenant" : "Occupée maintenant"}</strong>
            <span className="muted small"> · créneau {n.period.start} – {n.period.end}{n.reportCount > 0 ? ` · signalée occupée par ${n.reportCount} étudiant${n.reportCount > 1 ? "s" : ""}` : ""}</span>
          </div>
          {n.reportedByMe ? (
            <Button variant="secondary" size="small" loading={cancel.isPending} onClick={() => cancel.mutate()}>Retirer mon signalement</Button>
          ) : n.canReport ? (
            <Button variant="secondary" size="small" loading={report.isPending} onClick={() => report.mutate()}>En fait occupée</Button>
          ) : !verified && n.freeNow ? <span className="muted small">Vérifie ton compte pour signaler une salle occupée.</span> : null}
        </section>
      )}
      <ErrorAlert error={favorite.error ?? report.error ?? cancel.error} />

      <header className="room-week">
        <h2>{formatWeekRange(d.monday)} <span className="week-chip">Semaine {d.parity}</span></h2>
        <div className="tt-nav">
          <button type="button" className="icon-btn" aria-label="Semaine précédente" onClick={() => setWeek(addDays(d.monday, -7))}><Icon name="chevronLeft" /></button>
          <button type="button" className="btn btn-secondary btn-small" disabled={!week} onClick={() => setWeek(null)}>Cette semaine</button>
          <button type="button" className="icon-btn" aria-label="Semaine suivante" onClick={() => setWeek(addDays(d.monday, 7))}><Icon name="chevronRight" /></button>
        </div>
      </header>

      <div className="tt-list">
        {days.map((day) => (
          <section key={day.date} className={`tt-list-day${day.date === d.today ? " is-today" : ""}`} aria-label={formatLongDay(day.date)}>
            <h2>
              <span>{formatLongDay(day.date)}</span>
              {day.date === d.today && <span className="badge badge-primary">Aujourd'hui</span>}
              <span className="muted small">{day.closure ?? (!day.inPeriod ? "Hors période" : day.sessions.length === 0 ? "Libre toute la journée" : `${day.sessions.length} cours`)}</span>
            </h2>
            {day.sessions.length > 0 && (
              <ul>
                {day.sessions.map((s, i) => (
                  <li key={i}>
                    <span className="tt-list-time"><time>{s.start}</time><time>{s.end}</time></span>
                    <span className="tt-list-main">
                      <strong>{s.subject}</strong>
                      <span className="muted small" title={s.classes.join(", ")}>{[classesLabel(s.classes), s.teachers.join(", "), s.weeks !== "All" ? `Semaine ${s.weeks}` : null].filter(Boolean).join(" · ")}</span>
                    </span>
                    <KindPill kind={s.kind} />
                  </li>
                ))}
              </ul>
            )}
          </section>
        ))}
      </div>
      <p className="muted small rooms-foot">Selon l'emploi du temps officiel{d.syncedAt ? `, synchronisé le ${formatDateTime(d.syncedAt)}` : ""}. Un cours peut être déplacé sans que l'emploi du temps soit mis à jour.</p>
    </main>
  );
}

/** « LEEA1ATD1TP1, LEEA1ATD1TP2 +6 » : cours commun à beaucoup de classes, liste complète au survol. */
function classesLabel(classes: string[]) {
  return classes.length > 3 ? `${classes.slice(0, 2).join(", ")} +${classes.length - 2}` : classes.join(", ");
}
