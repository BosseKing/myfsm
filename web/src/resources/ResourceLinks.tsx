import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { SkeletonRows } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Modal } from "../components/Modal";
import { Button, ErrorAlert } from "../components/ui";
import { levelLabel, typeLabel } from "./resources";

export type ResourceLink = Schemas["ResourceLink"];

/** Ressources jointes à une annonce ou une publication : liens vers leur page (le fichier n'est jamais copié). */
export function ResourceLinkList({ links }: { links: ResourceLink[] }) {
  if (links.length === 0) return null;
  return (
    <ul className="res-links" aria-label="Ressources jointes">
      {links.map((r) => (
        <li key={r.id}>
          <Link to={`/ressources/${r.id}`} className="res-link">
            <Icon name="book" size={18} />
            <span className="res-link-text">
              <strong>{r.title}</strong>
              <span className="muted small">{typeLabel(r.type as Schemas["ResourceType"])} · {r.subjectName} · {r.program} {levelLabel(r.level)}</span>
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

const MAX = 3;

/**
 * « Joindre une ressource » : recherche parmi les ressources en ligne de ma filière et de mon niveau (ou les miennes),
 * 3 au plus. On joint un lien, jamais une copie du fichier.
 */
export function ResourcePicker({ value, onChange }: { value: ResourceLink[]; onChange: (links: ResourceLink[]) => void }) {
  const [open, setOpen] = useState(false);
  return (
    <div className="res-picker">
      {value.length > 0 && (
        <ul className="res-links" aria-label="Ressources jointes">
          {value.map((r) => (
            <li key={r.id} className="res-link">
              <Icon name="book" size={18} />
              <span className="res-link-text"><strong>{r.title}</strong><span className="muted small">{r.subjectName}</span></span>
              <button type="button" className="icon-btn" aria-label={`Retirer ${r.title}`} onClick={() => onChange(value.filter((x) => x.id !== r.id))}>
                <Icon name="x" size={16} />
              </button>
            </li>
          ))}
        </ul>
      )}
      {value.length < MAX && (
        <Button type="button" size="small" variant="secondary" onClick={() => setOpen(true)}>
          <Icon name="book" size={16} /> Joindre une ressource
        </Button>
      )}
      {open && <PickerModal selected={value} onClose={() => setOpen(false)} onPick={(r) => { onChange([...value, r]); setOpen(false); }} />}
    </div>
  );
}

function PickerModal({ selected, onPick, onClose }: { selected: ResourceLink[]; onPick: (r: ResourceLink) => void; onClose: () => void }) {
  const [q, setQ] = useState("");
  const [mine, setMine] = useState(false);
  const search = useQuery({
    queryKey: ["resources", "picker", mine, q],
    queryFn: async () => mine
      ? await call(api.GET("/api/resources/mine"))
      : (await call(api.GET("/api/resources", { params: { query: { q: q.trim() || undefined } } }))).items,
    retry: false,
  });
  const taken = new Set(selected.map((s) => s.id));
  const items = (search.data ?? []).filter((r) => r.status === "Visible" && !taken.has(r.id));
  return (
    <Modal title="Joindre une ressource" onClose={onClose}>
      <div className="form">
        <div className="segmented" role="radiogroup" aria-label="Où chercher">
          <button type="button" role="radio" aria-checked={!mine} onClick={() => setMine(false)}>Ma filière</button>
          <button type="button" role="radio" aria-checked={mine} onClick={() => setMine(true)}>Mes dépôts</button>
        </div>
        {!mine && <input type="search" aria-label="Rechercher une ressource" placeholder="Titre, matière…" value={q} onChange={(e) => setQ(e.target.value)} />}
        {search.isPending ? <SkeletonRows count={3} /> : search.isError ? <ErrorAlert error={search.error} />
          : items.length === 0 ? <p className="muted small">Aucune ressource en ligne à joindre.</p> : (
            <ul className="row-list res-pick-list">
              {items.slice(0, 20).map((r) => (
                <li key={r.id} className="row-item">
                  <div className="row-main">
                    <p className="row-title">{r.title}</p>
                    <p className="row-sub">{typeLabel(r.type)} · {r.subjectName} · {r.program} {levelLabel(r.level)}</p>
                  </div>
                  <Button type="button" size="small" variant="secondary"
                    onClick={() => onPick({ id: r.id, title: r.title, type: r.type, subjectName: r.subjectName, program: r.program, level: r.level })}>Joindre</Button>
                </li>
              ))}
            </ul>
          )}
        <p className="muted small">Un lien vers la ressource est ajouté : le fichier n'est pas copié. Si elle est retirée, le lien disparaît.</p>
      </div>
    </Modal>
  );
}
