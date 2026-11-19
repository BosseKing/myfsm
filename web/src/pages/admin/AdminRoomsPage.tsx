import "./admin.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { api, call } from "../../api/client";
import { confirmAction, EmptyState, SkeletonRows, toast } from "../../components/Feedback";
import { Icon } from "../../components/Icon";
import { Button, ErrorAlert } from "../../components/ui";
import { formatDate, formatDateTime } from "../../format";
import { ROOM_TYPES, roomTypeLabel, type AdminRoom, type RoomType } from "../../timetable/rooms";

/**
 * Salles : valeurs déduites du nom EduPage (en gris) et corrections de l'admin, jamais écrasées par la
 * synchronisation. La capacité n'est pas fournie par EduPage : à compléter ici.
 */
export function AdminRoomsPage() {
  const rooms = useQuery({ queryKey: ["admin", "rooms"], queryFn: () => call(api.GET("/api/admin/rooms")), retry: false });
  const [q, setQ] = useState("");
  const [onlyTodo, setOnlyTodo] = useState(false);
  const list = (rooms.data ?? []).filter((r) => (!q || r.name.toLowerCase().includes(q.toLowerCase()))
    && (!onlyTodo || (!r.hidden && (r.capacity == null || !(r.building ?? r.autoBuilding)))));
  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Salles</h1>
          <p className="muted">Bâtiment, type et étage sont déduits du nom EduPage (en gris) ; tes corrections ne sont jamais écrasées par la synchronisation. Masque ce qui n'est pas une salle de cours.</p>
        </div>
      </header>
      <div className="admin-filters">
        <input type="search" placeholder="Nom de la salle…" value={q} onChange={(e) => setQ(e.target.value)} aria-label="Rechercher une salle" />
        <label className="check"><input type="checkbox" checked={onlyTodo} onChange={(e) => setOnlyTodo(e.target.checked)} /> <span>À compléter (capacité ou bâtiment manquant)</span></label>
        {rooms.data && <span className="muted small">{list.length} / {rooms.data.length} salles</span>}
      </div>
      {rooms.isPending ? <SkeletonRows count={8} avatar={false} /> : rooms.isError ? <ErrorAlert error={rooms.error} /> : list.length === 0 ? (
        <EmptyState icon="pin" title="Aucune salle">Lance une synchronisation EduPage pour récupérer les salles.</EmptyState>
      ) : (
        <div className="table-wrap">
          <table className="admin-table rooms-table">
            <thead><tr><th>Salle</th><th>Bâtiment</th><th>Type</th><th className="num">Étage</th><th className="num">Places</th><th>Masquée</th><th className="num">Cours / sem.</th><th /></tr></thead>
            <tbody>{list.map((r) => <RoomRow key={r.key} r={r} />)}</tbody>
          </table>
        </div>
      )}
    </main>
  );
}

function RoomRow({ r }: { r: AdminRoom }) {
  const queryClient = useQueryClient();
  const [building, setBuilding] = useState(r.building ?? "");
  const [type, setType] = useState<RoomType | "">(r.type ?? "");
  const [floor, setFloor] = useState(r.floor?.toString() ?? "");
  const [capacity, setCapacity] = useState(r.capacity?.toString() ?? "");
  const [hidden, setHidden] = useState(r.hidden);
  const dirty = building !== (r.building ?? "") || type !== (r.type ?? "") || floor !== (r.floor?.toString() ?? "")
    || capacity !== (r.capacity?.toString() ?? "") || hidden !== r.hidden;
  const done = (message: string) => { void queryClient.invalidateQueries({ queryKey: ["admin", "rooms"] }); void queryClient.invalidateQueries({ queryKey: ["rooms"] }); toast(`${r.name} : ${message}`); };
  const save = useMutation({
    mutationFn: () => call(api.PUT("/api/admin/rooms/{key}", { params: { path: { key: r.key } }, body: {
      building: building.trim() || null, type: type || null, floor: floor === "" ? null : Number(floor), capacity: capacity === "" ? null : Number(capacity), hidden,
    } })),
    onSuccess: () => done("enregistré."),
  });
  const reset = useMutation({
    mutationFn: () => call(api.POST("/api/admin/rooms/{key}/reset", { params: { path: { key: r.key } } })),
    onSuccess: () => { setBuilding(""); setType(""); setFloor(""); done("valeurs déduites rétablies."); },
  });
  return (
    <tr className={hidden ? "is-muted" : undefined}>
      <td>
        <span className="cell-title">{r.name}</span>
        {r.adminUpdatedAt && <span className="muted small"> · corrigée par {r.adminUpdatedBy}, {formatDate(r.adminUpdatedAt)}</span>}
        <ErrorAlert error={save.error ?? reset.error} />
      </td>
      <td><input className="cell-input" value={building} placeholder={r.autoBuilding ?? "Inconnu"} onChange={(e) => setBuilding(e.target.value)} aria-label={`Bâtiment de ${r.name}`} /></td>
      <td>
        <select className="cell-input" value={type} onChange={(e) => setType(e.target.value as RoomType | "")} aria-label={`Type de ${r.name}`}>
          <option value="">Auto ({roomTypeLabel(r.autoType)})</option>
          {ROOM_TYPES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
      </td>
      <td className="num"><input className="cell-input cell-num" type="number" value={floor} placeholder={r.autoFloor?.toString() ?? "—"} onChange={(e) => setFloor(e.target.value)} aria-label={`Étage de ${r.name}`} /></td>
      <td className="num"><input className="cell-input cell-num" type="number" min={0} value={capacity} placeholder="—" onChange={(e) => setCapacity(e.target.value)} aria-label={`Places de ${r.name}`} /></td>
      <td><input type="checkbox" checked={hidden} onChange={(e) => setHidden(e.target.checked)} aria-label={`Masquer ${r.name}`} /></td>
      <td className="num" title={`Vue le ${formatDateTime(r.lastSeenAt)}`}>{r.sessionsPerWeek}</td>
      <td className="cell-actions">
        <Button size="small" disabled={!dirty} loading={save.isPending} onClick={() => save.mutate()}>Enregistrer</Button>
        {(r.building || r.type || r.floor != null) && <button type="button" className="btn-link small" onClick={() => reset.mutate()}>Valeurs déduites</button>}
      </td>
    </tr>
  );
}

/** Jours ou périodes sans cours : appliqués aux salles libres et à l'emploi du temps des classes. */
export function AdminClosuresPage() {
  const queryClient = useQueryClient();
  const closures = useQuery({ queryKey: ["admin", "closures"], queryFn: () => call(api.GET("/api/admin/timetable/closures")) });
  const [label, setLabel] = useState("");
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const refresh = () => { void queryClient.invalidateQueries({ queryKey: ["admin", "closures"] }); void queryClient.invalidateQueries({ queryKey: ["timetable"] }); void queryClient.invalidateQueries({ queryKey: ["rooms"] }); };
  const add = useMutation({
    mutationFn: () => call(api.POST("/api/admin/timetable/closures", { body: { label, startDate: start, endDate: end || start } })),
    onSuccess: (c) => { setLabel(""); setStart(""); setEnd(""); refresh(); toast(`« ${c.label} » ajouté.`); },
  });
  const remove = useMutation({
    mutationFn: (id: string) => call(api.DELETE("/api/admin/timetable/closures/{id}", { params: { path: { id } } })),
    onSuccess: () => { refresh(); toast("Période supprimée."); },
  });
  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Jours sans cours</h1>
          <p className="muted">Vacances, semaine d'examens… Ces jours-là, l'emploi du temps n'affiche aucun cours (avec ce libellé) et aucune salle n'est annoncée libre.</p>
        </div>
      </header>
      <form className="info-card closure-form" onSubmit={(e) => { e.preventDefault(); add.mutate(); }}>
        <h2>Ajouter une période</h2>
        <div className="closure-row">
          <label className="field"><span>Libellé</span><input required minLength={3} maxLength={120} value={label} placeholder="Vacances d'hiver" onChange={(e) => setLabel(e.target.value)} /></label>
          <label className="field"><span>Du</span><input type="date" required value={start} onChange={(e) => setStart(e.target.value)} /></label>
          <label className="field"><span>Au (inclus)</span><input type="date" value={end} min={start || undefined} onChange={(e) => setEnd(e.target.value)} /></label>
          <Button type="submit" loading={add.isPending} disabled={label.trim().length < 3 || !start}>Ajouter</Button>
        </div>
        <ErrorAlert error={add.error} />
      </form>
      {closures.isPending ? <SkeletonRows count={3} avatar={false} /> : closures.isError ? <ErrorAlert error={closures.error} /> : closures.data.length === 0 ? (
        <EmptyState icon="calendar" title="Aucun jour sans cours">Les dates de validité de l'emploi du temps EduPage s'appliquent seules.</EmptyState>
      ) : (
        <ul className="row-list">
          {closures.data.map((c) => (
            <li key={c.id} className="row-item">
              <span className="i-avatar" style={{ width: 40, height: 40 }}><Icon name="calendar" size={18} /></span>
              <div className="row-main">
                <p className="row-title"><strong>{c.label}</strong></p>
                <p className="row-sub">{c.startDate === c.endDate ? `Le ${formatDate(c.startDate)}` : `Du ${formatDate(c.startDate)} au ${formatDate(c.endDate)}`} · ajoutée par {c.createdBy}</p>
              </div>
              <div className="row-actions">
                <Button size="small" variant="secondary" onClick={() => void confirmAction({ title: `Supprimer « ${c.label} » ?`, danger: true }).then((ok) => { if (ok) remove.mutate(c.id); })}>Supprimer</Button>
              </div>
            </li>
          ))}
        </ul>
      )}
      <ErrorAlert error={remove.error} />
    </main>
  );
}
