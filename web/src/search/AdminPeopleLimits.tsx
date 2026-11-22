import { useQuery } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { formatDateTime, roleLabels } from "../format";

/**
 * Comptes qui ont atteint le plafond de recherches de personnes (300 par heure) pendant les 30 derniers jours :
 * signe possible d'aspiration de la liste des inscrits. Les termes recherchés ne sont jamais conservés.
 */
export function PeopleLimitsPanel({ onPick }: { onPick: (name: string) => void }) {
  const list = useQuery({ queryKey: ["admin", "search", "people-limits"], queryFn: () => call(api.GET("/api/admin/search/people-limits")), retry: false });
  if (!list.data || list.data.length === 0) return null;
  return (
    <section className="admin-alert-card" aria-label="Recherches de personnes plafonnées">
      <h2><Icon name="alert" size={18} /> Recherches de personnes plafonnées · 30 derniers jours</h2>
      <p className="muted small">Ces comptes ont dépassé 300 recherches de personnes en une heure (les personnes leur ont été masquées). Les termes recherchés ne sont pas conservés.</p>
      <ul className="row-list">
        {list.data.map((a) => (
          <li key={a.userId} className="row-item">
            <div className="row-main">
              <p className="row-title"><button type="button" className="btn-link" onClick={() => onPick(a.name)}><strong>{a.name}</strong></button>
                <span className="badge">{roleLabels[a.role as keyof typeof roleLabels] ?? a.role}</span></p>
              <p className="row-sub">{a.hours} heure{a.hours > 1 ? "s" : ""} plafonnée{a.hours > 1 ? "s" : ""} · dernière le {formatDateTime(a.lastAt)}</p>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
