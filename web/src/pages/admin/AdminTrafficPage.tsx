import "./admin.css";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { api, call, type Schemas } from "../../api/client";
import { Icon } from "../../components/Icon";
import { Button, ErrorAlert } from "../../components/ui";
import { confirmAction, SkeletonRows, toast } from "../../components/Feedback";
import { formatDateTime } from "../../format";
import { Kpi } from "./AdminDashboardPage";

type Decision = Schemas["TrafficDecision"];
type Kind = Schemas["ClientKind"];

const DECISIONS: Record<Decision, string> = {
  Autorisee: "Autorisée",
  RobotBloque: "Robot bloqué",
  IaBloquee: "IA bloquée",
  UsurpationBloquee: "Faux robot (usurpation)",
  LimiteDepassee: "Limite dépassée",
  IpBannie: "IP bannie",
};
const KINDS: Record<Kind, string> = {
  Navigateur: "Navigateur",
  Application: "Application",
  MoteurRecherche: "Moteur de recherche",
  RobotIa: "Robot d'IA",
  Aspirateur: "Aspirateur",
  Robot: "Robot",
  Vide: "Sans navigateur",
};
const PERIODS: [number, string][] = [[1, "1 heure"], [24, "24 heures"], [24 * 7, "7 jours"], [24 * 30, "30 jours"], [24 * 90, "90 jours"]];
const DURATIONS: [string, string][] = [["1", "1 heure"], ["24", "24 heures"], ["168", "7 jours"], ["720", "30 jours"], ["", "Jusqu'à levée"]];

const regions = (() => { try { return new Intl.DisplayNames(["fr"], { type: "region" }); } catch { return null; } })();
/** « TN » → « Tunisie » ; « LOCAL » → réseau local ; vide → inconnu. */
export function countryName(code: string | null | undefined): string {
  if (!code) return "Inconnu";
  if (code === "LOCAL") return "Réseau local";
  try { return regions?.of(code) ?? code; } catch { return code; }
}
const blockedDecision = (d: Decision) => d !== "Autorisee";

/**
 * Trafic : qui visite myFsm (IP, pays), robots bloqués (IA, aspirateurs, faux Google), limites de débit,
 * IP bannies (à la main ou automatiquement) et journal de chaque requête (conservé 90 jours).
 */
export function AdminTrafficPage() {
  const [hours, setHours] = useState(24);
  const [ipFilter, setIpFilter] = useState("");
  const summary = useQuery({
    queryKey: ["admin", "traffic", "summary", hours],
    queryFn: () => call(api.GET("/api/admin/traffic/summary", { params: { query: { hours } } })),
    placeholderData: keepPreviousData,
    refetchInterval: 60_000,
  });
  const s = summary.data;

  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Trafic</h1>
          <p className="muted">Robots d'IA et aspirateurs bloqués, seuls les robots Google vérifiés passent. Chaque requête est journalisée (IP, pays, page).</p>
        </div>
        <select aria-label="Période" value={hours} onChange={(e) => setHours(Number(e.target.value))}>
          {PERIODS.map(([h, l]) => <option key={h} value={h}>{l}</option>)}
        </select>
      </header>

      <div className="kpi-row">
        <Kpi label="Requêtes" value={s?.requests.toLocaleString("fr-FR")} />
        <Kpi label="Adresses IP" value={s?.uniqueIps.toLocaleString("fr-FR")} />
        <Kpi label="Robots bloqués" value={s?.blocked.toLocaleString("fr-FR")} />
        <Kpi label="Limites dépassées · IP bannies" value={s ? `${s.rateLimited} · ${s.banned}` : undefined} />
      </div>

      {summary.isPending ? <SkeletonRows count={4} /> : summary.isError ? <ErrorAlert error={summary.error} /> : s && (
        <div className="admin-grid">
          <section className="admin-panel">
            <div className="admin-panel-head"><h2>Pays</h2></div>
            <table className="admin-table">
              <thead><tr><th>Pays</th><th className="num">Requêtes</th><th className="num">Bloquées</th></tr></thead>
              <tbody>
                {s.countries.length === 0 && <tr><td colSpan={3} className="muted">Aucune requête.</td></tr>}
                {s.countries.map((c) => (
                  <tr key={c.country ?? "?"}><td>{countryName(c.country)}</td><td className="num">{c.requests}</td><td className="num">{c.blocked || ""}</td></tr>
                ))}
              </tbody>
            </table>
            {!s.geoIpAvailable && <p className="muted small">Base IP → pays absente : lancez <code>scripts/update-geoip.ps1</code>, puis redémarrez l'API.</p>}
          </section>

          <section className="admin-panel">
            <div className="admin-panel-head"><h2>Robots</h2></div>
            <table className="admin-table">
              <thead><tr><th>Robot</th><th>Type</th><th className="num">Requêtes</th></tr></thead>
              <tbody>
                {s.bots.length === 0 && <tr><td colSpan={3} className="muted">Aucun robot sur la période.</td></tr>}
                {s.bots.map((b) => <tr key={`${b.name}-${b.kind}`}><td>{b.name}</td><td>{KINDS[b.kind]}</td><td className="num">{b.requests}</td></tr>)}
              </tbody>
            </table>
          </section>

          <section className="admin-panel">
            <div className="admin-panel-head"><h2>Adresses les plus actives</h2></div>
            <table className="admin-table">
              <thead><tr><th>IP</th><th>Pays</th><th className="num">Requêtes</th><th className="num">Bloquées</th><th>Dernière</th></tr></thead>
              <tbody>
                {s.topIps.map((ip) => (
                  <tr key={ip.ip}>
                    <td><button type="button" className="btn-link" onClick={() => setIpFilter(ip.ip)} title="Voir ses requêtes">{ip.ip}</button></td>
                    <td>{countryName(ip.country)}</td>
                    <td className="num">{ip.requests}</td>
                    <td className="num">{ip.blocked || ""}</td>
                    <td className="small">{formatDateTime(ip.lastSeen)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>

          <section className="admin-panel">
            <div className="admin-panel-head"><h2>Requêtes par heure</h2></div>
            <HourBars data={s.perHour} />
          </section>
        </div>
      )}

      <Bans onPick={setIpFilter} />
      <Journal ip={ipFilter} setIp={setIpFilter} />

      <p className="muted small traffic-credit">
        Journal conservé {s?.retentionDays ?? 90} jours, puis effacé automatiquement. Les pays viennent d'une base locale :
        {" "}<a href="https://db-ip.com" target="_blank" rel="noopener noreferrer">IP Geolocation by DB-IP</a> (CC BY 4.0).
      </p>
    </main>
  );
}

function HourBars({ data }: { data: Schemas["HourStat"][] }) {
  if (data.length === 0) return <p className="muted small">Aucune requête.</p>;
  const max = Math.max(...data.map((h) => h.requests), 1);
  const recent = data.slice(-48);
  return (
    <ol className="traffic-bars" aria-label="Requêtes par heure (en orange : bloquées)">
      {recent.map((h) => (
        <li key={h.hour} title={`${formatDateTime(h.hour)} : ${h.requests} requêtes, ${h.blocked} bloquées`}>
          <span className="traffic-bar" style={{ height: `${(h.requests / max) * 100}%` }}>
            {h.blocked > 0 && <span className="traffic-bar-blocked" style={{ height: `${(h.blocked / h.requests) * 100}%` }} />}
          </span>
        </li>
      ))}
    </ol>
  );
}

function Bans({ onPick }: { onPick: (ip: string) => void }) {
  const queryClient = useQueryClient();
  const bans = useQuery({ queryKey: ["admin", "traffic", "bans"], queryFn: () => call(api.GET("/api/admin/traffic/bans")) });
  const [ip, setIp] = useState("");
  const [reason, setReason] = useState("");
  const [duration, setDuration] = useState("24");
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["admin", "traffic"] });
  const ban = useMutation({
    mutationFn: () => call(api.POST("/api/admin/traffic/bans", { body: { ip: ip.trim(), reason: reason.trim(), hours: duration ? Number(duration) : null } })),
    onSuccess: () => { toast(`${ip.trim()} est bannie.`); setIp(""); setReason(""); refresh(); },
  });
  const lift = useMutation({
    mutationFn: (value: string) => call(api.DELETE("/api/admin/traffic/bans/{ip}", { params: { path: { ip: value } } })),
    onSuccess: () => { toast("Bannissement levé."); refresh(); },
  });
  const submit = (e: FormEvent) => { e.preventDefault(); ban.mutate(); };

  return (
    <section className="admin-panel traffic-section">
      <div className="admin-panel-head"><h2>IP bannies</h2></div>
      <form className="admin-filters" onSubmit={submit}>
        <input placeholder="Adresse IP" aria-label="Adresse IP à bannir" value={ip} onChange={(e) => setIp(e.target.value)} />
        <input placeholder="Motif (ex. aspiration du site)" aria-label="Motif" value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} />
        <select aria-label="Durée" value={duration} onChange={(e) => setDuration(e.target.value)}>
          {DURATIONS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
        </select>
        <Button type="submit" size="small" loading={ban.isPending} disabled={!ip.trim() || !reason.trim()}>Bannir</Button>
      </form>
      <ErrorAlert error={ban.error ?? lift.error} />
      {bans.isPending ? <SkeletonRows count={2} /> : bans.isError ? <ErrorAlert error={bans.error} /> : (
        <table className="admin-table">
          <thead><tr><th>IP</th><th>Motif</th><th>Origine</th><th>Jusqu'au</th><th /></tr></thead>
          <tbody>
            {bans.data.length === 0 && <tr><td colSpan={5} className="muted">Aucune IP bannie.</td></tr>}
            {bans.data.map((b) => (
              <tr key={b.ip}>
                <td><button type="button" className="btn-link" onClick={() => onPick(b.ip)}>{b.ip}</button></td>
                <td>{b.reason}</td>
                <td>{b.manual ? "Administration" : "Automatique"}</td>
                <td className="small">{b.expiresAt ? formatDateTime(b.expiresAt) : "Levée manuelle"}</td>
                <td>
                  <Button size="small" variant="secondary" loading={lift.isPending && lift.variables === b.ip}
                    onClick={() => void confirmAction({ title: `Lever le bannissement de ${b.ip} ?` }).then((ok) => { if (ok) lift.mutate(b.ip); })}>
                    Lever
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}

function Journal({ ip, setIp }: { ip: string; setIp: (v: string) => void }) {
  const [country, setCountry] = useState("");
  const [decision, setDecision] = useState<Decision | "">("");
  const [blocked, setBlocked] = useState(false);
  const [before, setBefore] = useState<string | null>(null);
  const list = useQuery({
    queryKey: ["admin", "traffic", "requests", ip, country, decision, blocked, before],
    queryFn: () => call(api.GET("/api/admin/traffic/requests", { params: { query: {
      ip: ip.trim() || undefined, country: country.trim() || undefined, decision: decision || undefined, blocked: blocked || undefined, before: before ?? undefined, limit: 100,
    } } })),
    placeholderData: keepPreviousData,
  });
  const reset = () => setBefore(null);

  return (
    <section className="admin-panel traffic-section">
      <div className="admin-panel-head"><h2>Journal des requêtes</h2></div>
      <div className="admin-filters">
        <input type="search" placeholder="IP" aria-label="Filtrer par IP" value={ip} onChange={(e) => { setIp(e.target.value); reset(); }} />
        <input placeholder="Pays (TN, FR…)" aria-label="Filtrer par pays" maxLength={5} value={country} onChange={(e) => { setCountry(e.target.value); reset(); }} />
        <select aria-label="Décision" value={decision} onChange={(e) => { setDecision(e.target.value as Decision | ""); reset(); }}>
          <option value="">Toutes les décisions</option>
          {(Object.keys(DECISIONS) as Decision[]).map((d) => <option key={d} value={d}>{DECISIONS[d]}</option>)}
        </select>
        <label className="choice"><input type="checkbox" checked={blocked} onChange={(e) => { setBlocked(e.target.checked); reset(); }} /> Bloquées seulement</label>
      </div>
      {list.isPending ? <SkeletonRows count={5} /> : list.isError ? <ErrorAlert error={list.error} /> : (
        <>
          <div className="table-wrap">
            <table className="admin-table traffic-journal">
              <thead><tr><th>Heure</th><th>IP</th><th>Pays</th><th>Requête</th><th className="num">Statut</th><th>Client</th><th>Décision</th></tr></thead>
              <tbody>
                {list.data.items.length === 0 && <tr><td colSpan={7} className="muted">Aucune requête.</td></tr>}
                {list.data.items.map((r) => (
                  <tr key={r.id}>
                    <td className="small">{formatDateTime(r.at)}</td>
                    <td><button type="button" className="btn-link" onClick={() => { setIp(r.ip); reset(); }}>{r.ip}</button></td>
                    <td>{countryName(r.country)}</td>
                    <td><span className="cell-title">{r.method} {r.path}</span>{r.userAgent && <span className="cell-sub" title={r.userAgent}>{r.userAgent}</span>}</td>
                    <td className="num">{r.status}</td>
                    <td>{r.botName ?? KINDS[r.clientKind]}{r.botName && <span className="cell-sub">{KINDS[r.clientKind]}</span>}</td>
                    <td>{blockedDecision(r.decision) ? <span className="tag is-bad">{DECISIONS[r.decision]}</span> : <span className="tag">{DECISIONS[r.decision]}</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="actions">
            {before && <Button size="small" variant="secondary" onClick={reset}><Icon name="arrowUp" size={16} /> Plus récentes</Button>}
            {list.data.nextBefore && <Button size="small" variant="secondary" onClick={() => setBefore(list.data.nextBefore!)}>Plus anciennes <Icon name="arrowDown" size={16} /></Button>}
          </div>
        </>
      )}
    </section>
  );
}
