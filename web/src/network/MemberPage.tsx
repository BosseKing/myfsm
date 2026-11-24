import "./network.css";
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRef, useState } from "react";
import { Link, Navigate, useParams, useSearchParams } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { VerifyGate, ReportBox } from "../announcements/components";
import { formatDate } from "../format";
import { CommunityAvatar } from "../communities/components";
import { communityPath } from "../communities/communities";
import { confirmAction, EmptyState, SkeletonFeed, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Menu } from "../components/Menu";
import { Modal } from "../components/Modal";
import { PersonAvatar } from "../components/Social";
import { Button, ErrorAlert } from "../components/ui";
import { PictureEditor, ProfileEditor } from "./editors";
import { cannotRequestLabel, plural, useMyProfile, useNetworkAllowed, type ProfileView } from "./network";
import { NetworkComposerPrompt, NetworkPostCard, PeopleRows, TeacherBadge, useBlock } from "./posts";
import { Suggestions } from "./NetworkPage";

type Tab = "publications" | "apropos" | "ressources" | "connexions";

/** /profil : mon profil public. */
export function MyProfileRedirect() {
  const allowed = useNetworkAllowed();
  const me = useMyProfile();
  if (!allowed) return <main className="page"><VerifyGate title="Vérifie ton compte pour avoir un profil">Les profils sont réservés aux comptes vérifiés.</VerifyGate></main>;
  if (me.isError) return <main className="page"><ErrorAlert error={me.error} /></main>;
  if (!me.data) return <main className="page"><SkeletonFeed count={1} /></main>;
  return <Navigate to={`/membres/${me.data.handle}`} replace />;
}

/** Profil public /membres/{adresse} : bannière, photo, actions selon la relation, onglets. */
export function MemberPage() {
  const { handle = "" } = useParams();
  const allowed = useNetworkAllowed();
  const profile = useQuery({
    queryKey: ["network", "profile", handle],
    queryFn: () => call(api.GET("/api/profiles/{handle}", { params: { path: { handle } } })),
    enabled: allowed,
    retry: false,
  });
  const [params, setParams] = useSearchParams();
  const tab = (params.get("onglet") as Tab | null) ?? "publications";
  const setTab = (t: Tab) => setParams(t === "publications" ? {} : { onglet: t }, { replace: true });

  if (!allowed) {
    return <main className="page"><VerifyGate title="Vérifie ton compte pour voir les profils">Les profils sont réservés aux comptes vérifiés de la fac.</VerifyGate></main>;
  }
  if (profile.isPending) return <main className="page page-member"><SkeletonFeed count={2} label="Chargement du profil" /></main>;
  if (profile.isError) {
    return (
      <main className="page page-member">
        {profile.error instanceof ApiError && profile.error.status === 404
          ? <EmptyState icon="user" title="Profil introuvable">Ce profil n'existe pas ou n'est pas disponible.</EmptyState>
          : <ErrorAlert error={profile.error} />}
      </main>
    );
  }
  const p = profile.data;
  const tabs: [Tab, string][] = [["publications", "Publications"], ["apropos", "À propos"], ["ressources", `Ressources${p.resourceCount ? ` · ${p.resourceCount}` : ""}`], ["connexions", "Connexions"]];
  return (
    <main className="page page-member">
      <ProfileHeader p={p} />
      <div className="member-grid">
        <aside className="member-side" aria-label="À propos"><About p={p} /></aside>
        <section className="member-main">
          <div className="tabs member-tabs" role="group" aria-label="Sections du profil">
            {tabs.map(([key, label]) => (
              <button key={key} type="button" className={key === "apropos" ? "member-tab-about" : undefined} aria-pressed={tab === key} onClick={() => setTab(key)}>{label}</button>
            ))}
          </div>
          {tab === "publications" && <Posts p={p} />}
          {tab === "apropos" && <div className="member-about-mobile"><About p={p} /></div>}
          {tab === "ressources" && <Resources handle={p.handle} />}
          {tab === "connexions" && <Connections p={p} />}
        </section>
        <aside className="member-right" aria-label="Personnes que vous pourriez connaître"><Suggestions compact /></aside>
      </div>
    </main>
  );
}

function ProfileHeader({ p }: { p: ProfileView }) {
  const self = p.relation === "Moi";
  const [editing, setEditing] = useState(false);
  const [picture, setPicture] = useState<{ kind: "avatar" | "banner"; file: File } | null>(null);
  const avatarInput = useRef<HTMLInputElement>(null);
  const bannerInput = useRef<HTMLInputElement>(null);
  const queryClient = useQueryClient();
  const removePicture = useMutation({
    mutationFn: (kind: "avatar" | "banner") => call(api.DELETE(kind === "avatar" ? "/api/me/profile/avatar" : "/api/me/profile/banner")),
    onSuccess: (r) => { queryClient.setQueryData(["network", "me"], r); void queryClient.invalidateQueries({ queryKey: ["network"] }); toast("Image retirée."); },
  });
  const pick = (kind: "avatar" | "banner") => (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) setPicture({ kind, file });
    e.target.value = "";
  };
  const name = `${p.firstName} ${p.lastName}`;
  return (
    <section className="member-cover">
      <div className="member-banner" style={p.bannerUrl ? { backgroundImage: `url("${p.bannerUrl}")` } : undefined}>
        {self && (
          <Menu label="Modifier la bannière" className="member-banner-edit" trigger={<><Icon name="camera" size={16} /> <span className="label-long">Bannière</span></>}
            items={[
              { label: "Choisir une image", icon: "camera", onSelect: () => bannerInput.current?.click() },
              p.bannerUrl && { label: "Retirer la bannière", icon: "trash", danger: true, onSelect: () => removePicture.mutate("banner") },
            ]} />
        )}
      </div>
      <div className="member-cover-body">
        <div className="member-avatar">
          <PersonAvatar name={name} url={p.avatarUrl} size={128} />
          {self && (
            <Menu label="Modifier la photo" className="member-avatar-edit" trigger={<Icon name="camera" size={18} />}
              items={[
                { label: "Choisir une photo", icon: "camera", onSelect: () => avatarInput.current?.click() },
                p.avatarUrl && { label: "Retirer la photo", icon: "trash", danger: true, onSelect: () => removePicture.mutate("avatar") },
              ]} />
          )}
        </div>
        <div className="member-id">
          <h1>{name} <TeacherBadge role={p.role} /></h1>
          {p.classLabel && <p className="member-class">{p.classLabel}</p>}
          {p.bio && <p className="member-bio">{p.bio}</p>}
          <ConnectionsLine p={p} />
        </div>
        <div className="member-actions">
          {self ? (
            <>
              <Button onClick={() => setEditing(true)}><Icon name="file" size={16} /> Modifier le profil</Button>
              <Link className="btn btn-secondary" to="/parametres"><Icon name="settings" size={16} /> Paramètres</Link>
            </>
          ) : <RelationActions p={p} />}
        </div>
        {p.postingBan && (
          <p className="member-ban"><Icon name="alert" size={16} /> Publication suspendue jusqu'au {formatDate(p.postingBan.until)}{p.postingBan.reason ? ` : ${p.postingBan.reason}` : ""}. Tu peux toujours lire et consulter les profils.</p>
        )}
        <ErrorAlert error={removePicture.error} />
      </div>
      <input ref={avatarInput} type="file" accept="image/jpeg,image/png" hidden onChange={pick("avatar")} />
      <input ref={bannerInput} type="file" accept="image/jpeg,image/png" hidden onChange={pick("banner")} />
      {editing && <ProfileEditor profile={p} onClose={() => setEditing(false)} />}
      {picture && <PictureEditor kind={picture.kind} file={picture.file} onClose={() => setPicture(null)} />}
    </section>
  );
}

/** « 124 connexions · 6 en commun » avec quelques photos (sans noms si la personne a choisi « Moi seul »). */
function ConnectionsLine({ p }: { p: ProfileView }) {
  const [, setParams] = useSearchParams();
  const parts = [
    p.connectionCount !== null && p.connectionCount !== undefined && plural(p.connectionCount, "connexion"),
    p.relation !== "Moi" && p.mutualCount > 0 && `${p.mutualCount} en commun`,
  ].filter(Boolean);
  if (parts.length === 0) return null;
  return (
    <button type="button" className="member-connections" onClick={() => p.canSeeConnections && setParams({ onglet: "connexions" }, { replace: true })} disabled={!p.canSeeConnections}>
      {p.mutual.length > 0 && (
        <span className="member-mutual" aria-hidden>
          {p.mutual.map((m) => <PersonAvatar key={m.userId} name={m.name} url={m.avatarUrl} size={24} />)}
        </span>
      )}
      <span>{parts.join(" · ")}</span>
    </button>
  );
}

/** Se connecter / Demande envoyée / Accepter · Ignorer / Connecté ▾, et ⋯ (bloquer, signaler). */
function RelationActions({ p }: { p: ProfileView }) {
  const queryClient = useQueryClient();
  const [connecting, setConnecting] = useState(false);
  const [message, setMessage] = useState("");
  const [reporting, setReporting] = useState<Schemas["NetworkReportTarget"] | null>(null);
  const done = (text: string) => {
    toast(text);
    void queryClient.invalidateQueries({ queryKey: ["network"] });
    void queryClient.invalidateQueries({ queryKey: ["feed"] });
  };
  const send = useMutation({
    mutationFn: () => call(api.POST("/api/connections/requests", { body: { userId: p.userId, message: message.trim() || null } })),
    onSuccess: (r) => { setConnecting(false); setMessage(""); done(r.connected ? "Vous êtes maintenant connectés." : "Demande envoyée."); },
  });
  const answer = useMutation({
    mutationFn: (action: "accept" | "ignore" | "withdraw" | "remove") => {
      const id = p.requestId ?? "";
      switch (action) {
        case "accept": return call(api.POST("/api/connections/requests/{id}/accept", { params: { path: { id } } }));
        case "ignore": return call(api.POST("/api/connections/requests/{id}/ignore", { params: { path: { id } } }));
        case "withdraw": return call(api.DELETE("/api/connections/requests/{id}", { params: { path: { id } } }));
        default: return call(api.DELETE("/api/connections/{userId}", { params: { path: { userId: p.userId } } }));
      }
    },
    onSuccess: (_, action) => done({ accept: "Vous êtes maintenant connectés.", ignore: "Invitation ignorée.", withdraw: "Demande retirée.", remove: "Connexion supprimée." }[action]),
  });
  const report = useMutation({
    mutationFn: (v: { reason: Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/interactions/reports", { body: { content: { module: "Network", type: reporting ?? "Profil", id: p.userId }, ...v } })),
    onSuccess: () => { setReporting(null); toast("Merci, ton signalement a été transmis à l'administration."); },
  });
  const name = `${p.firstName} ${p.lastName}`;
  const block = useBlock({ userId: p.userId, name }, () => void queryClient.invalidateQueries({ queryKey: ["network", "profile"] }));
  const reason = cannotRequestLabel(p);

  return (
    <>
      {p.relation === "Aucune" && (p.canRequest
        ? <Button onClick={() => setConnecting(true)}><Icon name="plus" size={16} /> Se connecter</Button>
        : <span className="member-cannot muted small">{reason}</span>)}
      {p.relation === "DemandeEnvoyee" && (
        <Button variant="secondary" loading={answer.isPending} onClick={() => void confirmAction({ title: "Retirer ta demande ?" }).then((ok) => { if (ok) answer.mutate("withdraw"); })}>
          <Icon name="clock" size={16} /> Demande envoyée · Retirer
        </Button>
      )}
      {p.relation === "DemandeRecue" && (
        <>
          <Button loading={answer.isPending && answer.variables === "accept"} onClick={() => answer.mutate("accept")}><Icon name="check" size={16} /> Accepter</Button>
          <Button variant="secondary" loading={answer.isPending && answer.variables === "ignore"} onClick={() => answer.mutate("ignore")}>Ignorer</Button>
        </>
      )}
      {p.relation === "Connecte" && (
        <Menu label="Connexion" className="member-connected" trigger={<span className="btn btn-secondary"><Icon name="check" size={16} /> Connecté <Icon name="chevronDown" size={14} /></span>}
          items={[{ label: "Supprimer la connexion", icon: "x", danger: true, onSelect: () => void confirmAction({ title: `Supprimer la connexion avec ${name} ?`, message: "Vous ne verrez plus vos publications « Mes connexions » respectives.", danger: true }).then((ok) => { if (ok) answer.mutate("remove"); }) }]} />
      )}
      <Menu label="Plus d'actions"
        items={[
          !p.reportedByMe && { label: "Signaler le profil", icon: "flag", onSelect: () => setReporting("Profil") },
          p.avatarUrl && { label: "Signaler la photo", icon: "flag", onSelect: () => setReporting("Photo") },
          p.bannerUrl && { label: "Signaler la bannière", icon: "flag", onSelect: () => setReporting("Banniere") },
          { label: `Bloquer ${p.firstName}`, icon: "x", danger: true, onSelect: block },
        ]} />
      <ErrorAlert error={answer.error} />
      {connecting && (
        <Modal title={`Se connecter avec ${name}`} onClose={() => setConnecting(false)}
          footer={<><Button variant="secondary" onClick={() => setConnecting(false)}>Annuler</Button><Button loading={send.isPending} onClick={() => send.mutate()}>Envoyer</Button></>}>
          <div className="form">
            <label className="field">
              <span>Petit mot (facultatif)</span>
              <textarea rows={3} maxLength={200} value={message} autoFocus onChange={(e) => setMessage(e.target.value)} placeholder="Bonjour, on était ensemble en TD…" />
              <span className="hint">{message.length} / 200</span>
            </label>
            <ErrorAlert error={send.error} />
          </div>
        </Modal>
      )}
      {reporting && (
        <Modal title="Signaler" onClose={() => setReporting(null)}>
          <ReportBox title={reporting === "Photo" ? "Signaler la photo" : reporting === "Banniere" ? "Signaler la bannière" : "Signaler le profil"}
            pending={report.isPending} error={report.error} onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(null)} />
        </Modal>
      )}
    </>
  );
}

function About({ p }: { p: ProfileView }) {
  const links: [string | null | undefined, string][] = [[p.linkedIn, "LinkedIn"], [p.gitHub, "GitHub"], [p.website, "Portfolio"]];
  const shown = links.filter(([url]) => url);
  const empty = !p.bio && p.tags.length === 0 && shown.length === 0 && p.clubs.length === 0;
  return (
    <div className="member-about">
      {empty && <p className="muted small">{p.relation === "Moi" ? "Ajoute une bio, tes compétences et tes liens avec « Modifier le profil »." : "Rien à afficher pour l'instant."}</p>}
      {p.tags.length > 0 && (
        <section><h2>Compétences</h2><p className="member-tags">{p.tags.map((t) => <span key={t} className="net-tag">{t}</span>)}</p></section>
      )}
      {shown.length > 0 && (
        <section><h2>Liens</h2>
          <ul className="member-links">
            {shown.map(([url, label]) => (
              <li key={label}><a href={url!} target="_blank" rel="noopener noreferrer nofollow"><Icon name="arrowRight" size={14} /> {label}</a>
                <span className="muted small">{url!.replace(/^https:\/\/(www\.)?/, "").replace(/\/$/, "")}</span></li>
            ))}
          </ul>
        </section>
      )}
      {p.clubs.length > 0 && (
        <section><h2>Clubs</h2>
          <ul className="member-clubs">
            {p.clubs.map((c) => (
              <li key={c.clubId}>
                <Link to={communityPath({ kind: "Club", slug: c.slug })}>
                  <CommunityAvatar name={c.name} url={c.imageUrl} size={36} />
                  <span><strong>{c.name}</strong>{c.position && <span className="muted small">{c.position}</span>}</span>
                </Link>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}

function Posts({ p }: { p: ProfileView }) {
  const posts = useInfiniteQuery({
    queryKey: ["network", "posts", "profile", p.handle],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam }) => call(api.GET("/api/profiles/{handle}/posts", { params: { path: { handle: p.handle }, query: { cursor: pageParam ?? undefined } } })),
    getNextPageParam: (last) => last.nextCursor ?? null,
  });
  const items = posts.data?.pages.flatMap((x) => x.items) ?? [];
  return (
    <div className="feed-list">
      {p.relation === "Moi" && <NetworkComposerPrompt />}
      {posts.isPending ? <SkeletonFeed count={2} /> : posts.isError ? <ErrorAlert error={posts.error} />
        : items.length === 0 ? <EmptyState icon="feed" title="Aucune publication">{p.relation === "Moi" ? "Partage un projet, une photo, une bonne nouvelle…" : "Rien de visible pour toi pour l'instant."}</EmptyState>
          : items.map((post) => <NetworkPostCard key={post.id} post={post} onChanged={() => void posts.refetch()} />)}
      {posts.hasNextPage && <Button variant="secondary" loading={posts.isFetchingNextPage} onClick={() => void posts.fetchNextPage()}>Afficher plus</Button>}
    </div>
  );
}

function Resources({ handle }: { handle: string }) {
  const list = useQuery({ queryKey: ["network", "resources", handle], queryFn: () => call(api.GET("/api/profiles/{handle}/resources", { params: { path: { handle } } })) });
  if (list.isPending) return <SkeletonRows count={3} />;
  if (list.isError) return <ErrorAlert error={list.error} />;
  if (list.data.items.length === 0) return <EmptyState icon="book" title="Aucune ressource partagée">Les dépôts anonymes n'apparaissent jamais sur un profil.</EmptyState>;
  return (
    <ul className="row-list">
      {list.data.items.map((r) => (
        <li key={r.id} className="row-item">
          <Link to={`/ressources/${r.id}`} className="room-row-main">
            <span className="i-avatar" style={{ width: 40, height: 40 }}><Icon name="book" size={18} /></span>
            <span className="row-main"><span className="row-title"><strong>{r.title}</strong></span>
              <span className="row-sub">{[r.type, r.subjectName, `${r.program} ${r.level}`, formatDate(r.createdAt)].join(" · ")}</span></span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

function Connections({ p }: { p: ProfileView }) {
  const list = useQuery({
    queryKey: ["network", "profile-connections", p.handle],
    queryFn: () => call(api.GET("/api/profiles/{handle}/connections", { params: { path: { handle: p.handle } } })),
    enabled: p.canSeeConnections,
    retry: false,
  });
  const [q, setQ] = useState("");
  if (!p.canSeeConnections) {
    return <EmptyState icon="users" title="Liste privée">{p.mutualCount > 0 ? `${p.firstName} ne montre pas sa liste de connexions. Vous avez ${plural(p.mutualCount, "connexion")} en commun.` : `${p.firstName} ne montre pas sa liste de connexions.`}</EmptyState>;
  }
  if (list.isPending) return <SkeletonRows count={4} />;
  if (list.isError) return <ErrorAlert error={list.error} />;
  const shown = list.data.filter((c) => c.name.toLowerCase().includes(q.trim().toLowerCase()));
  return (
    <div className="stack">
      {list.data.length > 8 && <input type="search" placeholder="Rechercher une connexion" aria-label="Rechercher une connexion" value={q} onChange={(e) => setQ(e.target.value)} />}
      <div className="card"><PeopleRows people={shown} empty="Aucune connexion pour l'instant." /></div>
    </div>
  );
}
