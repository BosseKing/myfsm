import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useMuteToggle } from "../notifications/notifications";
import { useState, type ReactNode } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert } from "../components/ui";
import { CommentQueue } from "../interactions/Comments";
import { formatDate, formatDateTime } from "../format";
import {
  categoryLabel, communityPath, followerCount, formatBytes, memberCount, roleLabel, useCommunity,
  type CommunityDetail, type CommunityKind, type CommunityRole, type PersonDto,
} from "./communities";
import { CommunityAvatar, PostComposer, PostItem } from "./components";
import { CommunityForm } from "./DirectoryPages";
import { Menu } from "../components/Menu";
import { PersonAvatar, BackLink } from "../components/Social";
import { confirmAction } from "../components/Feedback";
import { Skeleton, SkeletonFeed, SkeletonRows } from "../components/Feedback";

type Tab = "publications" | "membres" | "apropos";

/**
 * Page d'un club ou d'un groupe, façon page de réseau social : bannière, logo, nom et chiffres, actions
 * (une principale, le reste dans ⋯), onglets soulignés. Ordinateur : « À propos » en colonne à gauche.
 */
export function CommunityPage({ kind }: { kind: CommunityKind }) {
  const { slug = "" } = useParams();
  const detail = useCommunity(kind, slug);
  const [params, setParams] = useSearchParams();
  const tab = (params.get("onglet") as Tab | null) ?? "publications";
  const back = kind === "Club" ? <BackLink to="/clubs">Clubs</BackLink> : <BackLink to="/groupes">Groupes</BackLink>;

  if (detail.isPending) return <main className="page page-community">{back}<CoverSkeleton /><SkeletonFeed count={2} /></main>;
  if (detail.isError) {
    return (
      <main className="page">
        {back}
        <Alert kind="error">{kind === "Club" ? "Club introuvable." : "Groupe introuvable : il n'existe pas ou tu n'en fais pas partie."}</Alert>
      </main>
    );
  }

  const d = detail.data;
  const c = d.community;
  const locked = !d.contentVisible && c.kind === "Groupe" && c.status === "Actif";
  const tabs: [Tab, string][] = [["publications", "Publications"], ["membres", "Membres"], ["apropos", "À propos"]];
  return (
    <main className="page page-community">
      {back}
      <CommunityHeader d={d} tabs={locked ? null : (
        <div className="tabs c-tabs" role="group" aria-label="Sections">
          {tabs.map(([k, l]) => (
            <button key={k} type="button" aria-pressed={tab === k} className={k === "apropos" ? "c-tab-about" : undefined}
              onClick={() => setParams(k === "publications" ? {} : { onglet: k }, { replace: true })}>{l}</button>
          ))}
        </div>
      )} />
      {c.status === "EnAttente" && <Alert kind="info">Demande en attente de validation par l'administration : le club n'est pas encore visible.</Alert>}
      {c.status === "Refuse" && <Alert kind="error"><strong>Demande refusée.</strong> {d.statusReason}</Alert>}
      {c.status === "Suspendu" && <Alert kind="warning"><strong>Suspendu par l'administration.</strong> {d.statusReason} Le contenu est masqué.</Alert>}

      {locked ? (
        <section className="res-empty c-locked">
          <Icon name="shield" size={28} />
          <p><strong>Seuls les membres voient les publications et la liste des membres.</strong></p>
          <p>{d.description}</p>
        </section>
      ) : (
        <div className="c-layout">
          <aside className="c-side"><About d={d} /></aside>
          <div className="c-main">
            {tab === "publications" && <Posts d={d} />}
            {tab === "membres" && <Members d={d} />}
            {tab === "apropos" && <div className="c-about-tab"><About d={d} /></div>}
          </div>
        </div>
      )}
    </main>
  );
}

function CommunityHeader({ d, tabs }: { d: CommunityDetail; tabs: ReactNode }) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const c = d.community;
  const isClub = c.kind === "Club";
  const [position, setPosition] = useState("");
  const [declaring, setDeclaring] = useState(false);
  const update = (next: CommunityDetail) => {
    queryClient.setQueryData(["communities", "detail", c.kind, c.slug], next);
    void queryClient.invalidateQueries({ queryKey: ["communities"], refetchType: "none" });
    void queryClient.invalidateQueries({ queryKey: ["feed"] });
  };
  const id = c.id;
  const follow = useMutation({
    mutationFn: () => c.iFollow ? call(api.DELETE("/api/communities/{id}/follow", { params: { path: { id } } })) : call(api.PUT("/api/communities/{id}/follow", { params: { path: { id } } })),
    onSuccess: update,
  });
  const declare = useMutation({
    mutationFn: () => call(api.POST("/api/communities/{id}/membership", { params: { path: { id } }, body: { position: position || null } })),
    onSuccess: (r) => { setDeclaring(false); update(r); },
  });
  const join = useMutation({ mutationFn: () => call(api.POST("/api/communities/{id}/join", { params: { path: { id } } })), onSuccess: update });
  const accept = useMutation({ mutationFn: () => call(api.POST("/api/communities/{id}/invitation/accept", { params: { path: { id } } })), onSuccess: update });
  const cancel = useMutation({
    mutationFn: () => call(api.DELETE("/api/communities/{id}/membership", { params: { path: { id } } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["communities"] }),
  });
  const leave = useMutation({
    mutationFn: () => call(api.POST("/api/communities/{id}/leave", { params: { path: { id } } })),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ["communities"] }); if (!isClub && c.visibility === "Secret") navigate("/groupes"); },
  });
  const role = roleLabel(c.myRole, c.kind);
  const active = c.status === "Actif";
  const inside = c.myMembership === "Confirme" || c.myRole !== "Aucun";
  const mute = useMuteToggle(`${isClub ? "club" : "group"}:${c.id}`, c.name);
  const pendingRequest = c.myMembership === "Declare" || c.myMembership === "Demande";

  return (
    <header className="c-cover">
      <div className="c-banner" aria-hidden />
      <div className="c-cover-body">
        <CommunityAvatar name={c.name} url={c.imageUrl} size={96} />
        <div className="c-cover-main">
          <h1>{c.name}</h1>
          <p className="c-cover-meta">
            <span>{isClub ? categoryLabel(c.category) : c.visibility === "Secret" ? "Groupe secret" : "Groupe visible"}</span>
            {isClub && <span>{followerCount(c.followerCount)}</span>}
            <span>{memberCount(c.memberCount)}</span>
          </p>
          {(role || c.myMembership === "Confirme") && (
            <p className="badges"><span className="role-badge">{role ?? "Membre"}</span></p>
          )}
        </div>
        {active && (
          <div className="c-cover-actions">
            {isClub && <Button size="small" variant={c.iFollow ? "secondary" : "primary"} loading={follow.isPending} onClick={() => follow.mutate()}>{c.iFollow ? "Abonné ✓" : "Suivre"}</Button>}
            {isClub && c.myMembership === "Aucun" && c.myRole === "Aucun" && !declaring && <Button variant="secondary" size="small" onClick={() => setDeclaring(true)}>Je suis membre</Button>}
            {!isClub && c.myMembership === "Aucun" && !d.rejoinBlockedUntil && <Button size="small" loading={join.isPending} onClick={() => join.mutate()}>Demander à rejoindre</Button>}
            {!isClub && c.myMembership === "Invite" && <Button size="small" loading={accept.isPending} onClick={() => accept.mutate()}>Accepter l'invitation</Button>}
            {pendingRequest && <span className="badge">Demande envoyée</span>}
            {d.canManage && <Link className="btn btn-secondary btn-small" to={`${communityPath(c)}/gerer`}><Icon name="shield" size={16} /> Gérer</Link>}
            <Menu label="Plus d'actions" items={[
              (inside || c.iFollow) && mute.item,
              pendingRequest && { label: "Annuler ma demande", icon: "x", onSelect: () => cancel.mutate() },
              inside && {
                label: isClub ? "Quitter le club" : "Quitter le groupe", icon: "logout", danger: true,
                onSelect: () => { void confirmAction({ title: isClub ? "Quitter ce club ?" : "Quitter ce groupe ?", danger: true }).then((ok) => { if (ok) leave.mutate(); }); },
              },
            ]} />
          </div>
        )}
      </div>
      {!isClub && c.myMembership === "Aucun" && d.rejoinBlockedUntil && (
        <p className="c-cover-note muted small">Nouvelle demande possible le {formatDate(d.rejoinBlockedUntil)}</p>
      )}
      {declaring && (
        <form className="c-declare" onSubmit={(e) => { e.preventDefault(); declare.mutate(); }}>
          <label className="field"><span className="small">Ton poste (facultatif)</span>
            <input maxLength={60} value={position} placeholder="Trésorier, chargé de communication…" onChange={(e) => setPosition(e.target.value)} /></label>
          <div className="actions">
            <Button type="submit" size="small" loading={declare.isPending}>Envoyer</Button>
            <Button type="button" variant="secondary" size="small" onClick={() => setDeclaring(false)}>Annuler</Button>
          </div>
          <p className="hint">Un administrateur du club confirmera ta participation. Seuls les membres confirmés apparaissent sur la page du club et sur ton profil.</p>
        </form>
      )}
      <div className="c-cover-errors"><ErrorAlert error={follow.error ?? declare.error ?? join.error ?? accept.error ?? leave.error ?? cancel.error} /></div>
      {tabs}
    </header>
  );
}

function Posts({ d }: { d: CommunityDetail }) {
  const queryClient = useQueryClient();
  const id = d.community.id;
  const posts = useInfiniteQuery({
    queryKey: ["posts", "community", id],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam }) => call(api.GET("/api/communities/{id}/posts", { params: { path: { id }, query: { cursor: pageParam ?? undefined } } })),
    getNextPageParam: (last) => last.nextCursor ?? null,
    refetchInterval: (q) => (q.state.data?.pages.some((p) => p.items.some((i) => i.status === "EnTraitement")) ? 10_000 : false),
  });
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["posts", "community", id] });
  const items = posts.data?.pages.flatMap((p) => p.items) ?? [];
  return (
    <section className="c-posts">
      {d.canPublish && <div id="publier"><PostComposer community={d} onPublished={refresh} /></div>}
      {posts.isPending ? <SkeletonFeed count={2} /> : posts.isError ? <ErrorAlert error={posts.error} /> : items.length === 0 ? (
        <p className="feed-empty">Aucune publication pour l'instant.</p>
      ) : (
        <div className="feed-list">
          {items.map((p) => <PostItem key={p.post.id} dto={p} showCommunity={false} onChange={refresh} />)}
        </div>
      )}
      {posts.hasNextPage && <div className="feed-more"><Button variant="secondary" loading={posts.isFetchingNextPage} onClick={() => void posts.fetchNextPage()}>Afficher plus</Button></div>}
    </section>
  );
}

function Members({ d }: { d: CommunityDetail }) {
  const people = useQuery({
    queryKey: ["communities", "people", d.community.id],
    queryFn: () => call(api.GET("/api/communities/{id}/people", { params: { path: { id: d.community.id } } })),
  });
  if (people.isPending) return <SkeletonRows count={5} />;
  if (people.isError) return <ErrorAlert error={people.error} />;
  const team = people.data.filter((p) => p.role !== "Aucun");
  const members = people.data.filter((p) => p.role === "Aucun");
  return (
    <section className="c-people">
      {team.length > 0 && <PeopleList title={d.community.kind === "Club" ? "Équipe" : "Administration"} people={team} kind={d.community.kind} />}
      <PeopleList title={`Membres (${members.length})`} people={members} kind={d.community.kind} empty="Aucun membre confirmé pour l'instant." />
    </section>
  );
}

export function PeopleList({ title, people, kind, empty, actions }: {
  title: string; people: PersonDto[]; kind: CommunityKind; empty?: string; actions?: (p: PersonDto) => ReactNode;
}) {
  return (
    <div className="c-people-block">
      <h2 className="feed-section-title">{title}</h2>
      {people.length === 0 ? <p className="muted small">{empty}</p> : (
        <ul className="c-person-list">
          {people.map((p) => (
            <li key={p.userId}>
              {/* Photo et lien vers le profil ; compte bloqué : nom seul, sans lien. */}
              {p.handle
                ? <Link to={`/membres/${p.handle}`} tabIndex={-1} aria-hidden><PersonAvatar name={p.name} url={p.avatarUrl} size={40} /></Link>
                : <PersonAvatar name={p.name} size={40} />}
              <span className="c-person-main">
                <strong>{p.handle ? <Link to={`/membres/${p.handle}`} className="c-person-link">{p.name}</Link> : p.name}{p.isMe && " (moi)"}</strong>
                <span className="muted small">{[roleLabel(p.role, kind), p.position, p.classLabel ?? (p.accountRole === "Enseignant" ? "Enseignant" : null)].filter(Boolean).join(" · ")}</span>
              </span>
              {actions?.(p)}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function About({ d }: { d: CommunityDetail }) {
  return (
    <section className="card c-about">
      <h2>À propos</h2>
      <p className="c-description">{d.description}</p>
      <dl className="kv res-kv">
        {d.contact && <><dt>Contact</dt><dd>{d.contact}</dd></>}
        <dt>Créé le</dt><dd>{formatDate(d.createdAt)}</dd>
        {d.community.kind === "Groupe" && <><dt>Type</dt><dd>{d.community.visibility === "Secret" ? "Secret (sur invitation)" : "Visible (sur demande)"}</dd></>}
      </dl>
    </section>
  );
}

// ======================= Gestion =======================

type ManageTab = "demandes" | "membres" | "inviter" | "moderation" | "parametres";
const MANAGE_ICONS: Record<ManageTab, import("../components/Icon").IconName> = {
  demandes: "mail", membres: "users", inviter: "plus", moderation: "flag", parametres: "shield",
};

/** Gérer : demandes, membres et rôles, invitations (groupes), modération, paramètres, quota vidéo, historique. */
export function ManagePage({ kind }: { kind: CommunityKind }) {
  const { slug = "" } = useParams();
  const detail = useCommunity(kind, slug);
  const [tab, setTab] = useState<ManageTab>("demandes");
  if (detail.isPending) return <main className="page page-wide-md"><SkeletonRows count={4} /></main>;
  if (detail.isError || !detail.data.canManage) return <main className="page"><Alert kind="error">Réservé aux administrateurs.</Alert></main>;
  const d = detail.data;
  const isClub = kind === "Club";
  const tabs: [ManageTab, string][] = [["demandes", "Demandes"], ["membres", "Membres et rôles"], ...(!isClub ? [["inviter", "Inviter"] as [ManageTab, string]] : []),
    ["moderation", "Modération"], ["parametres", "Paramètres"]];
  return (
    <main className="page page-wide-md page-manage">
      <BackLink to={communityPath(d.community)}>{d.community.name}</BackLink>
      <header className="manage-head">
        <CommunityAvatar name={d.community.name} url={d.community.imageUrl} size={48} />
        <div><h1>Gérer {isClub ? "le club" : "le groupe"}</h1><p className="muted small">{d.community.name}</p></div>
      </header>
      <div className="manage-layout">
        <nav className="tabs manage-nav" role="group" aria-label="Gestion">
          {tabs.map(([k, l]) => <button key={k} type="button" aria-pressed={tab === k} onClick={() => setTab(k)}><Icon name={MANAGE_ICONS[k]} size={18} /> {l}</button>)}
        </nav>
        <div className="manage-content">
          {tab === "demandes" && <Requests d={d} />}
          {tab === "membres" && <ManageMembers d={d} />}
          {tab === "inviter" && <Invite d={d} />}
          {tab === "moderation" && <CommunityModeration d={d} />}
          {tab === "parametres" && (
            <>
              {isClub && d.videoQuotaBytes != null && (
                <section className="info-card">
                  <h2>Stockage vidéo</h2>
                  <p className="small"><strong>{formatBytes(d.videoUsedBytes ?? 0)}</strong> utilisés sur {formatBytes(d.videoQuotaBytes)}</p>
                  <span className="upload-progress"><span style={{ width: `${Math.min(100, ((d.videoUsedBytes ?? 0) / d.videoQuotaBytes) * 100)}%` }} /></span>
                </section>
              )}
              <Settings d={d} />
            </>
          )}
        </div>
      </div>
    </main>
  );
}

function usePeople(id: string, status?: "Declare" | "Demande" | "Invite") {
  return useQuery({
    queryKey: ["communities", "people", id, status ?? "all"],
    queryFn: () => call(api.GET("/api/communities/{id}/people", { params: { path: { id }, query: { status } } })),
  });
}

function Requests({ d }: { d: CommunityDetail }) {
  const queryClient = useQueryClient();
  const id = d.community.id;
  const isClub = d.community.kind === "Club";
  const requests = usePeople(id, isClub ? "Declare" : "Demande");
  const invited = usePeople(id, "Invite");
  const act = useMutation({
    mutationFn: ({ userId, action }: { userId: string; action: "confirm" | "refuse" }) =>
      action === "confirm" ? call(api.POST("/api/communities/{id}/people/{userId}/confirm", { params: { path: { id, userId } } }))
        : call(api.POST("/api/communities/{id}/people/{userId}/refuse", { params: { path: { id, userId } } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["communities"] }),
  });
  if (requests.isPending) return <SkeletonRows count={3} />;
  return (
    <section className="c-people">
      <PeopleList title={isClub ? "Déclarations « Je suis membre »" : "Demandes à rejoindre"} people={requests.data ?? []} kind={d.community.kind}
        empty="Aucune demande en attente." actions={(p) => (
          <span className="actions">
            <Button size="small" onClick={() => act.mutate({ userId: p.userId, action: "confirm" })}>Confirmer</Button>
            <Button size="small" variant="secondary" onClick={() => act.mutate({ userId: p.userId, action: "refuse" })}>Refuser</Button>
          </span>
        )} />
      {!isClub && <PeopleList title="Invitations envoyées" people={invited.data ?? []} kind={d.community.kind} empty="Aucune invitation en attente."
        actions={(p) => <Button size="small" variant="secondary" onClick={() => act.mutate({ userId: p.userId, action: "refuse" })}>Annuler</Button>} />}
      <ErrorAlert error={act.error} />
    </section>
  );
}

function ManageMembers({ d }: { d: CommunityDetail }) {
  const queryClient = useQueryClient();
  const id = d.community.id;
  const kind = d.community.kind;
  const people = usePeople(id);
  const iAmOwner = d.community.myRole === "Responsable";
  const done = () => void queryClient.invalidateQueries({ queryKey: ["communities"] });
  const setRole = useMutation({
    mutationFn: ({ userId, role }: { userId: string; role: CommunityRole }) => call(api.PUT("/api/communities/{id}/people/{userId}/role", { params: { path: { id, userId } }, body: { role } })),
    onSuccess: done,
  });
  const remove = useMutation({
    mutationFn: (userId: string) => call(api.POST("/api/communities/{id}/people/{userId}/remove", { params: { path: { id, userId } } })),
    onSuccess: done,
  });
  const transfer = useMutation({
    mutationFn: (userId: string) => call(api.POST("/api/communities/{id}/transfer", { params: { path: { id } }, body: { userId } })),
    onSuccess: done,
  });
  if (people.isPending) return <SkeletonRows count={3} />;
  if (people.isError) return <ErrorAlert error={people.error} />;
  const roles: CommunityRole[] = kind === "Club" ? ["Aucun", "Redacteur", "Admin"] : ["Aucun", "Admin"];
  return (
    <section className="c-people">
      <p className="muted small">
        {kind === "Club" ? "Rédacteurs : publient. Administrateurs : gèrent le club, les membres et publient." : "Administrateurs : gèrent le groupe, les membres et les invitations."}
        {" "}Seul le {kind === "Club" ? "responsable" : "créateur"} nomme les administrateurs et peut transmettre son rôle.
      </p>
      <PeopleList title="Membres" people={people.data} kind={kind} actions={(p) => p.isMe || p.role === "Responsable" ? null : (
        <span className="actions">
          {p.membership === "Confirme" && (
            <select aria-label={`Rôle de ${p.name}`} value={p.role} onChange={(e) => setRole.mutate({ userId: p.userId, role: e.target.value as CommunityRole })}
              disabled={!iAmOwner && (p.role === "Admin")}>
              {roles.map((r) => <option key={r} value={r} disabled={!iAmOwner && r === "Admin"}>{roleLabel(r, kind) ?? "Membre"}</option>)}
            </select>
          )}
          {iAmOwner && p.membership === "Confirme" && (
            <Button size="small" variant="secondary" onClick={() => void confirmAction({ title: `Transmettre ton rôle de ${kind === "Club" ? "responsable" : "créateur"} à ${p.name} ? Tu deviendras administrateur.` }).then((ok) => { if (ok) transfer.mutate(p.userId); })}>Passation</Button>
          )}
          <Button size="small" variant="secondary" onClick={() => void confirmAction({ title: `Retirer ${p.name} ?${kind === "Groupe" ? " Il ne pourra pas redemander à rejoindre pendant 30 jours." : ""}`, danger: true }).then((ok) => { if (ok) remove.mutate(p.userId); })}>Retirer</Button>
        </span>
      )} />
      <ErrorAlert error={setRole.error ?? remove.error ?? transfer.error} />
    </section>
  );
}

function Invite({ d }: { d: CommunityDetail }) {
  const queryClient = useQueryClient();
  const [q, setQ] = useState("");
  const [results, setResults] = useState<import("../api/client").Schemas["UserSearchResult"][]>([]);
  const search = useMutation({
    mutationFn: () => call(api.GET("/api/users/search", { params: { query: { q } } })),
    onSuccess: setResults,
  });
  const invite = useMutation({
    mutationFn: (userId: string) => call(api.POST("/api/communities/{id}/invitations", { params: { path: { id: d.community.id } }, body: { userIds: [userId] } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["communities", "people"] }),
  });
  const outcome: Record<string, string> = { Invited: "Invitation envoyée", AlreadyInvited: "Déjà invité", AlreadyMember: "Déjà membre", Confirmed: "Ajouté (il avait demandé)", Unavailable: "Indisponible", DailyLimit: "Limite du jour atteinte" };
  const last = invite.data?.[0];
  return (
    <section className="card form">
      <form className="row" onSubmit={(e) => { e.preventDefault(); if (q.trim().length >= 3) search.mutate(); }}>
        <label className="field"><span className="small">Nom ou prénom (3 caractères minimum)</span>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Ex. : Ben Ali" /></label>
        <Button type="submit" disabled={q.trim().length < 3} loading={search.isPending}><Icon name="search" size={16} /> Chercher</Button>
      </form>
      <p className="hint">Seuls les comptes vérifiés qui acceptent d'apparaître dans les recherches sont proposés (10 résultats au plus). L'invitation doit être acceptée : personne n'est ajouté de force. 50 invitations par jour.</p>
      <ErrorAlert error={search.error ?? invite.error} />
      {last && <Alert kind="info">{outcome[last.outcome] ?? last.outcome}</Alert>}
      {results.length > 0 && (
        <ul className="c-person-list">
          {results.map((u) => (
            <li key={u.userId}>
              <span className="c-person-main"><strong>{u.name}</strong><span className="muted small">{u.classLabel}</span></span>
              <Button size="small" loading={invite.isPending && invite.variables === u.userId} onClick={() => invite.mutate(u.userId)}>Inviter</Button>
            </li>
          ))}
        </ul>
      )}
      {search.isSuccess && results.length === 0 && <p className="muted small">Personne ne correspond.</p>}
    </section>
  );
}

export function CommunityModeration({ d }: { d: CommunityDetail }) {
  const queryClient = useQueryClient();
  const queue = useQuery({ queryKey: ["communities", "moderation", d.community.id], queryFn: () => call(api.GET("/api/communities/{id}/moderation", { params: { path: { id: d.community.id } } })) });
  const [notes, setNotes] = useState<Record<string, string>>({});
  const act = useMutation({
    mutationFn: ({ type, targetId, action }: { type: "Publication" | "Commentaire"; targetId: string; action: "remove" | "restore" | "escalate" }) =>
      action === "escalate" ? call(api.POST("/api/community-moderation/{type}/{targetId}/escalate", { params: { path: { type, targetId } } }))
        : action === "remove" ? call(api.POST("/api/community-moderation/{type}/{targetId}/remove", { params: { path: { type, targetId } }, body: { reason: null, note: notes[targetId] ?? "" } }))
          : call(api.POST("/api/community-moderation/{type}/{targetId}/restore", { params: { path: { type, targetId } }, body: { reason: null, note: null } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["communities", "moderation"] }),
  });
  if (queue.isPending) return <SkeletonRows count={3} />;
  if (queue.isError) return <ErrorAlert error={queue.error} />;
  const isGroup = d.community.kind === "Groupe";
  return (
    <section className="res-list">
      <p className="muted small">{!isGroup
        ? "Commentaires signalés sous les publications du club. Les publications du club signalées sont examinées par l'administration."
        : "Publications et commentaires signalés. Masqués automatiquement à 3 signalements. Sans traitement sous 72 h, ils sont transmis à l'administration."}</p>
      {isGroup && <h3 className="feed-section-title">Publications</h3>}
      {!isGroup ? null : queue.data.length === 0 ? <p className="res-empty">Aucune publication signalée.</p> : queue.data.map((r) => (
        <article key={r.targetId} className="card mod-card">
          <p className="ann-line"><span>{r.targetType === "Publication" ? "Publication" : "Commentaire"}</span><span aria-hidden>·</span><span>{r.authorName}</span>
            {r.escalated && <span className="tag">Transmis à l'administration</span>}</p>
          <p className="comment-body">{r.excerpt}</p>
          <p className="mod-reasons"><strong>{r.reportCount} signalement{r.reportCount > 1 ? "s" : ""}</strong>{r.comments.map((c, i) => <span key={i}>« {c} »</span>)}</p>
          <div className="mod-actions">
            <input placeholder="Explication (obligatoire pour retirer)" value={notes[r.targetId] ?? ""} onChange={(e) => setNotes({ ...notes, [r.targetId]: e.target.value })} />
            <Button size="small" disabled={!notes[r.targetId]?.trim() || (d.community.kind === "Club" && r.targetType === "Publication")} onClick={() => act.mutate({ type: r.targetType, targetId: r.targetId, action: "remove" })}>Retirer</Button>
            <Button size="small" variant="secondary" onClick={() => act.mutate({ type: r.targetType, targetId: r.targetId, action: "restore" })}>Remettre en ligne</Button>
            {d.community.kind === "Groupe" && !r.escalated && <Button size="small" variant="secondary" onClick={() => act.mutate({ type: r.targetType, targetId: r.targetId, action: "escalate" })}>Transmettre</Button>}
          </div>
        </article>
      ))}
      <ErrorAlert error={act.error} />
      <h3 className="feed-section-title">Commentaires</h3>
      <CommentQueue module="Communities" scope={d.community.id} linkTo={(c) => `/publications/${c.id}#commentaires`}
        actions={isGroup ? (i) => <Button size="small" variant="secondary" loading={act.isPending}
          onClick={() => act.mutate({ type: "Commentaire", targetId: i.comment.id, action: "escalate" })}>Transmettre</Button> : undefined} />
    </section>
  );
}

function Settings({ d }: { d: CommunityDetail }) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const history = useQuery({ queryKey: ["communities", "history", d.community.id], queryFn: () => call(api.GET("/api/communities/{id}/history", { params: { path: { id: d.community.id } } })) });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/communities/{id}", { params: { path: { id: d.community.id } } })),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ["communities"] }); navigate(d.community.kind === "Club" ? "/clubs" : "/groupes", { replace: true }); },
  });
  return (
    <>
      <CommunityForm kind={d.community.kind} initial={d} onDone={(next) => {
        void queryClient.invalidateQueries({ queryKey: ["communities"] });
        navigate(`${communityPath(next.community)}/gerer`, { replace: true });
      }} />
      {history.data && history.data.length > 0 && (
        <section className="card">
          <h2>Historique</h2>
          <ol className="res-history">
            {history.data.map((h, i) => <li key={i}><strong>{h.action}</strong><span className="muted small"> · {h.actorName} · {formatDateTime(h.createdAt)}</span>{h.note && <p className="small">{h.note}</p>}</li>)}
          </ol>
        </section>
      )}
      {d.community.myRole === "Responsable" && (
        <section className="card c-danger">
          <h2>Supprimer</h2>
          <p className="muted small">Le contenu disparaît immédiatement ; les fichiers sont effacés ensuite. Cette action ne peut pas être annulée.</p>
          <Button variant="danger" loading={remove.isPending} onClick={() => void confirmAction({ title: `Supprimer définitivement « ${d.community.name} » ?`, danger: true }).then((ok) => { if (ok) remove.mutate(); })}>Supprimer {d.community.kind === "Club" ? "le club" : "le groupe"}</Button>
          <ErrorAlert error={remove.error} />
        </section>
      )}
    </>
  );
}

/** Squelette de l'en-tête d'un club ou d'un groupe (bannière, logo, nom). */
function CoverSkeleton() {
  return (
    <div className="c-cover" aria-hidden>
      <div className="c-banner" />
      <div className="c-cover-body">
        <Skeleton width={96} height={96} radius={16} className="c-cover-sk-avatar" />
        <div className="sk-col"><Skeleton width="50%" height={28} /><Skeleton width="35%" /></div>
      </div>
    </div>
  );
}
