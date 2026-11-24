import "./admin.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { api, call, type Schemas } from "../../api/client";
import { categoryLabel, communityPath, memberCount } from "../../communities/communities";
import { CommunityAvatar } from "../../communities/components";
import { Alert, Button, ErrorAlert } from "../../components/ui";
import { CommentQueue } from "../../interactions/Comments";
import { formatDate } from "../../format";
import { confirmAction, SkeletonRows } from "../../components/Feedback";

type Status = Schemas["CommunityStatus"];
type Kind = Schemas["CommunityKind"];

const STATUS_LABELS: Record<Status, string> = { EnAttente: "En attente", Refuse: "Refusé", Actif: "Actif", Suspendu: "Suspendu", Supprime: "Supprimé" };

/** Clubs et groupes : demandes de club à valider, suspension, réattribution du rôle de responsable. */
export function AdminCommunitiesPage() {
  const [status, setStatus] = useState<Status | "">("EnAttente");
  const [kind, setKind] = useState<Kind | "">("");
  const [q, setQ] = useState("");
  const list = useQuery({
    queryKey: ["admin", "communities", status, kind, q],
    queryFn: () => call(api.GET("/api/admin/communities", { params: { query: { status: status || undefined, kind: kind || undefined, q: q || undefined } } })),
  });

  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Clubs et groupes</h1>
          <p className="muted">Valider les demandes de club, suspendre un club ou un groupe, réattribuer le rôle de responsable. Chaque action est tracée.</p>
        </div>
      </header>
      <div className="admin-filters">
        <input type="search" placeholder="Nom…" aria-label="Rechercher" value={q} onChange={(e) => setQ(e.target.value)} />
        <select aria-label="Statut" value={status} onChange={(e) => setStatus(e.target.value as Status | "")}>
          <option value="">Tous les statuts</option>
          {(["EnAttente", "Actif", "Suspendu", "Refuse"] as Status[]).map((s) => <option key={s} value={s}>{STATUS_LABELS[s]}</option>)}
        </select>
        <select aria-label="Type" value={kind} onChange={(e) => setKind(e.target.value as Kind | "")}>
          <option value="">Clubs et groupes</option>
          <option value="Club">Clubs</option>
          <option value="Groupe">Groupes</option>
        </select>
      </div>
      {list.isPending ? <SkeletonRows count={3} /> : list.isError ? <ErrorAlert error={list.error} /> : list.data.length === 0 ? (
        <p className="res-empty">{status === "EnAttente" ? "Aucune demande de club en attente." : "Aucun résultat."}</p>
      ) : (
        <div className="res-list">{list.data.map((d) => <CommunityAdminRow key={d.community.id} d={d} />)}</div>
      )}
    </main>
  );
}

function CommunityAdminRow({ d }: { d: Schemas["CommunityDetail"] }) {
  const queryClient = useQueryClient();
  const c = d.community;
  const [reason, setReason] = useState("");
  const [owner, setOwner] = useState("");
  const [open, setOpen] = useState(false);
  const done = () => { setReason(""); void queryClient.invalidateQueries({ queryKey: ["admin", "communities"] }); };
  const id = c.id;
  const act = useMutation({
    mutationFn: (action: "approve" | "reject" | "suspend" | "restore") =>
      action === "approve" ? call(api.POST("/api/admin/communities/{id}/approve", { params: { path: { id } } }))
        : action === "reject" ? call(api.POST("/api/admin/communities/{id}/reject", { params: { path: { id } }, body: { reason } }))
          : action === "suspend" ? call(api.POST("/api/admin/communities/{id}/suspend", { params: { path: { id } }, body: { reason } }))
            : call(api.POST("/api/admin/communities/{id}/restore", { params: { path: { id } }, body: { reason: reason || null } })),
    onSuccess: done,
  });
  const people = useQuery({
    queryKey: ["admin", "communities", "people", id],
    queryFn: () => call(api.GET("/api/communities/{id}/people", { params: { path: { id } } })),
    enabled: open,
  });
  const reassign = useMutation({
    mutationFn: () => call(api.POST("/api/admin/communities/{id}/owner", { params: { path: { id } }, body: { userId: owner, reason } })),
    onSuccess: () => { setOpen(false); done(); },
  });

  return (
    <article className="admin-panel c-admin-row">
      <div className="c-admin-head">
        <CommunityAvatar name={c.name} url={c.imageUrl} size={44} />
        <span className="c-card-main">
          <span className="c-card-line">{c.kind === "Club" ? `Club · ${categoryLabel(c.category)}` : c.visibility === "Secret" ? "Groupe secret" : "Groupe visible"} · créé le {formatDate(d.createdAt)}</span>
          {c.status === "Actif" ? <Link className="cell-title" to={communityPath(c)}>{c.name}</Link> : <strong>{c.name}</strong>}
          <span className="muted small">{memberCount(c.memberCount)}{d.contact && ` · contact : ${d.contact}`}</span>
        </span>
        <span className={`tag${c.status === "EnAttente" ? " is-warn" : c.status === "Suspendu" || c.status === "Refuse" ? " is-bad" : ""}`}>{STATUS_LABELS[c.status]}</span>
      </div>
      <p className="small c-description">{d.description}</p>
      {d.statusReason && <p className="small muted">Motif : {d.statusReason}</p>}
      <div className="mod-actions">
        <input placeholder={c.status === "EnAttente" ? "Motif (obligatoire pour refuser)" : "Motif (obligatoire pour suspendre ou réattribuer)"} value={reason} onChange={(e) => setReason(e.target.value)} />
        {c.status === "EnAttente" && <>
          <Button size="small" loading={act.isPending && act.variables === "approve"} onClick={() => act.mutate("approve")}>Valider</Button>
          <Button size="small" variant="secondary" disabled={!reason.trim()} onClick={() => act.mutate("reject")}>Refuser</Button>
        </>}
        {c.status === "Actif" && <Button size="small" variant="secondary" disabled={!reason.trim()} onClick={() => void confirmAction({ title: `Suspendre « ${c.name} » ? Son contenu sera masqué.`, danger: true }).then((ok) => { if (ok) act.mutate("suspend"); })}>Suspendre</Button>}
        {c.status === "Suspendu" && <Button size="small" onClick={() => act.mutate("restore")}>Réactiver</Button>}
        {(c.status === "Actif" || c.status === "Suspendu") && <Button size="small" variant="secondary" onClick={() => setOpen(!open)}>Réattribuer le responsable</Button>}
      </div>
      {open && (
        <div className="mod-actions">
          {people.isPending ? <SkeletonRows count={3} /> : (
            <select aria-label="Nouveau responsable" value={owner} onChange={(e) => setOwner(e.target.value)}>
              <option value="">Choisir un membre confirmé…</option>
              {(people.data ?? []).filter((p) => p.membership === "Confirme" && p.role !== "Responsable").map((p) => <option key={p.userId} value={p.userId}>{p.name}{p.classLabel ? ` (${p.classLabel})` : ""}</option>)}
            </select>
          )}
          <Button size="small" disabled={!owner || !reason.trim()} loading={reassign.isPending} onClick={() => reassign.mutate()}>Réattribuer</Button>
        </div>
      )}
      {open && <Alert kind="info">À utiliser si le responsable est parti ou inactif. L'ancien responsable devient administrateur ; l'action est tracée avec le motif.</Alert>}
      <ErrorAlert error={act.error ?? reassign.error ?? people.error} />
    </article>
  );
}

/** Onglet « Clubs & groupes » de la modération (administration). */
export function CommunityPlatformQueue() {
  const queryClient = useQueryClient();
  const queue = useQuery({ queryKey: ["moderation", "communities"], queryFn: () => call(api.GET("/api/moderation/communities")) });
  const [notes, setNotes] = useState<Record<string, string>>({});
  const act = useMutation({
    mutationFn: ({ type, targetId, remove }: { type: Schemas["ReportTarget"]; targetId: string; remove: boolean }) =>
      remove ? call(api.POST("/api/community-moderation/{type}/{targetId}/remove", { params: { path: { type, targetId } }, body: { reason: null, note: notes[targetId] ?? "" } }))
        : call(api.POST("/api/community-moderation/{type}/{targetId}/restore", { params: { path: { type, targetId } }, body: { reason: null, note: null } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["moderation", "communities"] }),
  });
  if (queue.isPending) return <SkeletonRows count={3} />;
  if (queue.isError) return <ErrorAlert error={queue.error} />;
  return (
    <div className="res-list">
      <p className="muted small mod-intro">Tout contenu signalé des clubs et des groupes, ceux transmis par leurs administrateurs (ou sans traitement depuis 72 h) en tête. Seuls les éléments signalés sont visibles, même dans un groupe secret ; chaque décision est tracée avec son motif.</p>
      {queue.data.length === 0 ? <p className="res-empty">Aucune publication à modérer.</p> : queue.data.map((r) => (
        <article key={r.targetId} className="card mod-card">
          <p className="ann-line">
            <span>{r.communityKind === "Club" ? "Club" : "Groupe"} · {r.communityName}</span><span aria-hidden>·</span>
            <span>{r.targetType === "Publication" ? "Publication" : "Commentaire"} de {r.authorName}</span>
            {r.escalated && <span className="tag">Transmis</span>}
          </p>
          <p className="comment-body">{r.excerpt}</p>
          <p className="mod-reasons"><strong>{r.reportCount} signalement{r.reportCount > 1 ? "s" : ""}</strong>{r.comments.map((c, i) => <span key={i}>« {c} »</span>)}</p>
          <div className="mod-actions">
            <input placeholder="Explication (obligatoire pour retirer)" value={notes[r.targetId] ?? ""} onChange={(e) => setNotes({ ...notes, [r.targetId]: e.target.value })} />
            <Button size="small" disabled={!notes[r.targetId]?.trim()} onClick={() => act.mutate({ type: r.targetType, targetId: r.targetId, remove: true })}>Retirer</Button>
            <Button size="small" variant="secondary" onClick={() => act.mutate({ type: r.targetType, targetId: r.targetId, remove: false })}>Remettre en ligne</Button>
          </div>
        </article>
      ))}
      <ErrorAlert error={act.error} />
      <h2 className="feed-section-title">Commentaires signalés</h2>
      <CommentQueue module="Communities" linkTo={(c) => `/publications/${c.id}#commentaires`} />
    </div>
  );
}
