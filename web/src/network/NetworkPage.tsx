import "./network.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { formatRelative } from "../announcements/announcements";
import { VerifyGate } from "../announcements/components";
import { confirmAction, EmptyState, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Button, ErrorAlert } from "../components/ui";
import { plural, useMyProfile, useNetworkAllowed, type RequestDto, type SuggestionDto } from "./network";
import { PeopleRows, PersonLinkAvatar, PersonName, personMeta } from "./posts";

type Tab = "invitations" | "connexions" | "envoyees";

/** Réseau : invitations reçues (avec le petit mot), connexions, demandes envoyées ; suggestions à côté. */
export function NetworkPage() {
  const allowed = useNetworkAllowed();
  const [params, setParams] = useSearchParams();
  const tab = (params.get("onglet") as Tab | null) ?? "invitations";
  const summary = useQuery({ queryKey: ["network", "summary"], queryFn: () => call(api.GET("/api/connections/summary")), enabled: allowed });
  const me = useMyProfile();
  if (!allowed) {
    return <main className="page"><VerifyGate title="Vérifie ton compte pour rejoindre le réseau">Les connexions et les profils sont réservés aux comptes vérifiés de la fac.</VerifyGate></main>;
  }
  const received = summary.data?.receivedRequests ?? 0;
  const tabs: [Tab, string][] = [
    ["invitations", `Invitations${received ? ` · ${received}` : ""}`],
    ["connexions", `Mes connexions${summary.data ? ` · ${summary.data.connections}` : ""}`],
    ["envoyees", "Envoyées"],
  ];
  return (
    <main className="page page-network">
      <div className="network-grid">
        <section className="network-main">
          <header className="network-head">
            <h1>Réseau</h1>
            {me.data && <Link to={`/membres/${me.data.handle}`} className="btn btn-secondary btn-small"><Icon name="user" size={16} /> Mon profil</Link>}
          </header>
          <div className="tabs" role="group" aria-label="Réseau">
            {tabs.map(([key, label]) => (
              <button key={key} type="button" aria-pressed={tab === key} onClick={() => setParams(key === "invitations" ? {} : { onglet: key }, { replace: true })}>{label}</button>
            ))}
          </div>
          {tab === "invitations" && <Requests direction="Recues" />}
          {tab === "envoyees" && <Requests direction="Envoyees" />}
          {tab === "connexions" && <MyConnections />}
        </section>
        <aside className="network-side" aria-label="Personnes que vous pourriez connaître"><Suggestions /></aside>
      </div>
    </main>
  );
}

function useRefreshNetwork() {
  const queryClient = useQueryClient();
  return () => {
    void queryClient.invalidateQueries({ queryKey: ["network"] });
    void queryClient.invalidateQueries({ queryKey: ["feed"] });
  };
}

function Requests({ direction }: { direction: "Recues" | "Envoyees" }) {
  const list = useQuery({
    queryKey: ["network", "requests", direction],
    queryFn: () => call(api.GET("/api/connections/requests", { params: { query: { direction } } })),
  });
  if (list.isPending) return <SkeletonRows count={3} />;
  if (list.isError) return <ErrorAlert error={list.error} />;
  if (list.data.length === 0) {
    return direction === "Recues"
      ? <EmptyState icon="users" title="Aucune invitation en attente">Les demandes de connexion que tu reçois s'affichent ici, avec leur petit mot.</EmptyState>
      : <EmptyState icon="users" title="Aucune demande envoyée">Retrouve des camarades dans les suggestions ou depuis leur profil.</EmptyState>;
  }
  return <ul className="net-requests">{list.data.map((r) => <RequestRow key={r.id} r={r} direction={direction} />)}</ul>;
}

function RequestRow({ r, direction }: { r: RequestDto; direction: "Recues" | "Envoyees" }) {
  const refresh = useRefreshNetwork();
  const act = useMutation({
    mutationFn: (action: "accept" | "decline" | "ignore" | "withdraw") => {
      const path = { params: { path: { id: r.id } } };
      switch (action) {
        case "accept": return call(api.POST("/api/connections/requests/{id}/accept", path));
        case "decline": return call(api.POST("/api/connections/requests/{id}/decline", path));
        case "ignore": return call(api.POST("/api/connections/requests/{id}/ignore", path));
        default: return call(api.DELETE("/api/connections/requests/{id}", path));
      }
    },
    onSuccess: (_, action) => {
      toast({ accept: `Vous êtes maintenant connectés avec ${r.person.name}.`, decline: "Invitation refusée.", ignore: "Invitation ignorée.", withdraw: "Demande retirée." }[action]);
      refresh();
    },
  });
  return (
    <li className="net-request">
      <PersonLinkAvatar person={r.person} size={56} />
      <div className="net-request-main">
        <PersonName person={r.person} className="net-people-name" />
        <span className="muted small">{[personMeta(r.person), formatRelative(r.createdAt)].filter(Boolean).join(" · ")}</span>
        {r.message && <p className="net-request-message">« {r.message} »</p>}
      </div>
      <div className="net-request-actions">
        {direction === "Recues" ? (
          <>
            <Button size="small" loading={act.isPending && act.variables === "accept"} onClick={() => act.mutate("accept")}>Accepter</Button>
            <Button size="small" variant="secondary" loading={act.isPending && act.variables === "ignore"} onClick={() => act.mutate("ignore")} title="L'expéditeur n'est pas prévenu">Ignorer</Button>
            <button type="button" className="btn-link small" onClick={() => void confirmAction({ title: "Refuser cette invitation ?", message: `${r.person.name} ne pourra pas te renvoyer de demande pendant 30 jours.` }).then((ok) => { if (ok) act.mutate("decline"); })}>Refuser</button>
          </>
        ) : (
          <Button size="small" variant="secondary" loading={act.isPending} onClick={() => act.mutate("withdraw")}>Retirer</Button>
        )}
      </div>
      <ErrorAlert error={act.error} />
    </li>
  );
}

function MyConnections() {
  const [q, setQ] = useState("");
  const refresh = useRefreshNetwork();
  const list = useQuery({ queryKey: ["network", "connections"], queryFn: () => call(api.GET("/api/connections")) });
  const remove = useMutation({
    mutationFn: (userId: string) => call(api.DELETE("/api/connections/{userId}", { params: { path: { userId } } })),
    onSuccess: () => { toast("Connexion supprimée."); refresh(); },
  });
  if (list.isPending) return <SkeletonRows count={4} />;
  if (list.isError) return <ErrorAlert error={list.error} />;
  if (list.data.length === 0) return <EmptyState icon="users" title="Pas encore de connexion">Commence par les suggestions : ta classe, ton niveau, tes clubs.</EmptyState>;
  const words = q.trim().toLowerCase().split(/\s+/).filter(Boolean);
  const shown = list.data.filter((c) => words.every((w) => c.person.name.toLowerCase().includes(w)));
  return (
    <div className="stack">
      <label className="room-finder-field">
        <Icon name="search" size={18} />
        <input type="search" placeholder={`Rechercher parmi ${plural(list.data.length, "connexion")}`} aria-label="Rechercher une connexion" value={q} onChange={(e) => setQ(e.target.value)} />
      </label>
      <div className="card">
        <PeopleRows people={shown.map((c) => c.person)} empty="Aucune connexion ne correspond."
          actions={(p) => (
            <button type="button" className="btn-link small" onClick={() => void confirmAction({ title: `Retirer ${p.name} de tes connexions ?`, danger: true }).then((ok) => { if (ok) remove.mutate(p.userId); })}>Retirer</button>
          )} />
      </div>
      <ErrorAlert error={remove.error} />
    </div>
  );
}

/** Personnes que vous pourriez connaître, avec la raison (« 3 connexions en commun », « Même classe »…). */
export function Suggestions({ compact }: { compact?: boolean }) {
  const list = useQuery({ queryKey: ["network", "suggestions"], queryFn: () => call(api.GET("/api/connections/suggestions")), staleTime: 60_000 });
  if (list.isPending) return compact ? null : <SkeletonRows count={3} />;
  if (list.isError || list.data.length === 0) {
    return compact ? null : <section className="side-card"><h2 className="side-title"><span>Personnes que vous pourriez connaître</span></h2><p className="muted small">Aucune suggestion pour l'instant.</p></section>;
  }
  return (
    <section className="side-card net-suggestions">
      <h2 className="side-title"><span>Personnes que vous pourriez connaître</span></h2>
      <ul>{list.data.slice(0, compact ? 3 : 12).map((s) => <SuggestionRow key={s.person.userId} s={s} />)}</ul>
      {compact && <Link to="/reseau" className="side-more">Voir le réseau <Icon name="arrowRight" size={16} /></Link>}
    </section>
  );
}

function SuggestionRow({ s }: { s: SuggestionDto }) {
  const refresh = useRefreshNetwork();
  const [sent, setSent] = useState(false);
  const send = useMutation({
    mutationFn: () => call(api.POST("/api/connections/requests", { body: { userId: s.person.userId, message: null } })),
    onSuccess: (r) => { setSent(true); toast(r.connected ? "Vous êtes maintenant connectés." : "Demande envoyée."); refresh(); },
  });
  return (
    <li className="net-suggestion">
      <PersonLinkAvatar person={s.person} size={44} />
      <span className="net-people-main">
        <PersonName person={s.person} className="net-people-name" />
        <span className="muted small">{s.reason}</span>
      </span>
      {sent ? <span className="muted small"><Icon name="check" size={14} /> Envoyée</span>
        : <Button size="small" variant="secondary" loading={send.isPending} onClick={() => send.mutate()} aria-label={`Se connecter avec ${s.person.name}`}><Icon name="plus" size={14} /> Se connecter</Button>}
      {send.isError && <ErrorAlert error={send.error} />}
    </li>
  );
}
