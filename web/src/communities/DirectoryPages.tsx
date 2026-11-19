import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link, NavLink, useNavigate, useParams, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { ReportBox, VerifyGate } from "../announcements/components";
import { Icon } from "../components/Icon";
import { Button, ErrorAlert, Loading } from "../components/ui";
import { isForbidden } from "../resources/resources";
import {
  CLUB_CATEGORIES, communityPath, uploadLogo,
  type ClubCategory, type CommunityDetail, type CommunityKind,
} from "./communities";
import { CommunityAvatar, CommunityCard, PostCard, PostComments } from "./components";

/** Sous-onglets de l'onglet Clubs. */
export function ClubsTabs() {
  return (
    <nav className="sub-tabs" aria-label="Clubs et groupes">
      <NavLink to="/clubs" end>Clubs</NavLink>
      <NavLink to="/groupes">Groupes</NavLink>
    </nav>
  );
}

function useVerified() {
  const user = useMe();
  return !isStudent(user) || user.isVerified;
}

function Gate() {
  return (
    <VerifyGate title="Les clubs et les groupes sont réservés aux comptes vérifiés">
      Confirme ton adresse universitaire (ou demande à ton délégué) pour suivre les clubs, rejoindre des groupes et publier.
    </VerifyGate>
  );
}

function useDebounced(value: string, delay = 300) {
  const [v, setV] = useState(value);
  useEffect(() => { const t = setTimeout(() => setV(value), delay); return () => clearTimeout(t); }, [value, delay]);
  return v;
}

/** Annuaire des clubs : recherche, catégories, mes clubs. */
export function ClubsPage() {
  const verified = useVerified();
  const [params, setParams] = useSearchParams();
  const category = (params.get("categorie") as ClubCategory | null) ?? null;
  const [text, setText] = useState(params.get("q") ?? "");
  const q = useDebounced(text.trim());
  const list = useQuery({
    queryKey: ["communities", "clubs", q, category],
    queryFn: () => call(api.GET("/api/communities/clubs", { params: { query: { q: q || undefined, category: category ?? undefined } } })),
    enabled: verified,
    retry: false,
  });
  const mine = useQuery({ queryKey: ["communities", "clubs", "mine"], queryFn: () => call(api.GET("/api/communities/clubs/mine")), enabled: verified, retry: false });

  return (
    <main className="page page-wide-md">
      <ClubsTabs />
      <header className="res-head">
        <div>
          <h1>Clubs</h1>
          <p className="muted">Les clubs de la FSM, validés par l'administration. Suis-les pour voir leurs publications dans ton fil.</p>
        </div>
        {verified && <Link className="btn" to="/clubs/nouveau"><Icon name="plus" size={18} /> Créer un club</Link>}
      </header>
      {!verified ? <Gate /> : (
        <>
          {mine.data && mine.data.length > 0 && !q && !category && (
            <section className="res-section c-mine">
              <h2>Mes clubs</h2>
              <div className="c-grid">{mine.data.map((c) => <CommunityCard key={c.id} c={c} />)}</div>
            </section>
          )}
          <section className="res-section">
            <h2>Tous les clubs</h2>
            <div className="c-toolbar">
              <label className="res-search">
                <Icon name="search" size={18} />
                <input type="search" placeholder="Rechercher un club" aria-label="Rechercher un club" value={text} onChange={(e) => setText(e.target.value)} />
              </label>
              <div className="chips" role="group" aria-label="Catégorie">
                <button type="button" className="chip" aria-pressed={category === null} onClick={() => setParams({}, { replace: true })}>Toutes</button>
                {CLUB_CATEGORIES.map(([k, l]) => (
                  <button key={k} type="button" className="chip" aria-pressed={category === k} onClick={() => setParams({ categorie: k ?? "" }, { replace: true })}>{l}</button>
                ))}
              </div>
            </div>
            {list.isPending ? <Loading /> : list.isError ? <ErrorAlert error={list.error} /> : list.data.items.length === 0 ? (
              <p className="res-empty">{q || category ? "Aucun club ne correspond." : "Aucun club pour l'instant. Lance le premier !"}</p>
            ) : (
              <div className="c-grid">{list.data.items.map((c) => <CommunityCard key={c.id} c={c} />)}</div>
            )}
          </section>
        </>
      )}
    </main>
  );
}

/** Groupes : invitations reçues, mes groupes, recherche parmi les groupes visibles. */
export function GroupsPage() {
  const verified = useVerified();
  const queryClient = useQueryClient();
  const [text, setText] = useState("");
  const q = useDebounced(text.trim());
  const mine = useQuery({ queryKey: ["communities", "groups", "mine"], queryFn: () => call(api.GET("/api/communities/groups/mine")), enabled: verified, retry: false });
  const invitations = useQuery({ queryKey: ["communities", "invitations"], queryFn: () => call(api.GET("/api/communities/invitations")), enabled: verified, retry: false });
  const search = useQuery({
    queryKey: ["communities", "groups", "search", q],
    queryFn: () => call(api.GET("/api/communities/groups", { params: { query: { q: q || undefined } } })),
    enabled: verified,
  });
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["communities"] });
  const respond = useMutation({
    mutationFn: ({ id, action }: { id: string; action: "accept" | "decline" | "ignore" }) =>
      action === "accept" ? call(api.POST("/api/communities/{id}/invitation/accept", { params: { path: { id } } }))
        : action === "decline" ? call(api.POST("/api/communities/{id}/invitation/decline", { params: { path: { id } } }))
          : call(api.POST("/api/communities/{id}/invitation/ignore", { params: { path: { id } } })),
    onSuccess: refresh,
  });

  return (
    <main className="page page-wide-md">
      <ClubsTabs />
      <header className="res-head">
        <div>
          <h1>Groupes</h1>
          <p className="muted">Des espaces libres entre étudiants : révisions, projets, colocation… Le contenu n'est visible que par les membres.</p>
        </div>
        {verified && <Link className="btn" to="/groupes/nouveau"><Icon name="plus" size={18} /> Créer un groupe</Link>}
      </header>
      {!verified ? <Gate /> : (
        <>
          {invitations.data && invitations.data.length > 0 && (
            <section className="res-section">
              <h2>Invitations</h2>
              <div className="res-list">
                {invitations.data.map((inv) => (
                  <div key={inv.group.id} className="c-invite">
                    <CommunityAvatar name={inv.group.name} url={inv.group.imageUrl} size={40} />
                    <span className="c-card-main">
                      <strong>{inv.group.name}</strong>
                      <span className="muted small">Invité par {inv.invitedBy} · {inv.group.visibility === "Secret" ? "groupe secret" : "groupe visible"} · {inv.group.memberCount} membres</span>
                    </span>
                    <span className="actions">
                      <Button size="small" onClick={() => respond.mutate({ id: inv.group.id, action: "accept" })}>Accepter</Button>
                      <Button size="small" variant="secondary" onClick={() => respond.mutate({ id: inv.group.id, action: "decline" })}>Refuser</Button>
                      <button type="button" className="btn-link small" onClick={() => confirm("Ne plus jamais recevoir d'invitation de ce groupe ?") && respond.mutate({ id: inv.group.id, action: "ignore" })}>Ignorer ce groupe</button>
                    </span>
                  </div>
                ))}
              </div>
              <ErrorAlert error={respond.error} />
            </section>
          )}
          <section className="res-section">
            <h2>Mes groupes</h2>
            {mine.isPending ? <Loading /> : mine.isError ? <ErrorAlert error={mine.error} /> : mine.data.length === 0 ? (
              <p className="res-empty">Tu ne fais partie d'aucun groupe. Crée-en un ou rejoins un groupe visible.</p>
            ) : <div className="c-grid">{mine.data.map((c) => <CommunityCard key={c.id} c={c} />)}</div>}
          </section>
          <section className="res-section">
            <h2>Trouver un groupe</h2>
            <label className="res-search">
              <Icon name="search" size={18} />
              <input type="search" placeholder="Nom du groupe" aria-label="Rechercher un groupe" value={text} onChange={(e) => setText(e.target.value)} />
            </label>
            <p className="muted small c-hint">Les groupes secrets n'apparaissent jamais ici : on y entre seulement sur invitation.</p>
            {search.isPending ? <Loading /> : search.isError ? <ErrorAlert error={search.error} /> : search.data.length === 0 ? (
              <p className="res-empty">Aucun groupe visible ne correspond.</p>
            ) : <div className="c-grid">{search.data.map((c) => <CommunityCard key={c.id} c={c} />)}</div>}
          </section>
        </>
      )}
    </main>
  );
}

/** Formulaire commun : demande de club, création de groupe, modification. */
export function CommunityForm({ kind, initial, onDone }: { kind: CommunityKind; initial?: CommunityDetail; onDone: (d: CommunityDetail) => void }) {
  const [name, setName] = useState(initial?.community.name ?? "");
  const [description, setDescription] = useState(initial?.description ?? "");
  const [category, setCategory] = useState<ClubCategory | null>(initial?.community.category ?? null);
  const [contact, setContact] = useState(initial?.contact ?? "");
  const [visibility, setVisibility] = useState(initial?.community.visibility ?? "Visible");
  const [logo, setLogo] = useState<{ id: string | null; url: string | null }>({ id: initial?.imageId ?? null, url: initial?.community.imageUrl ?? null });
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const file = useRef<HTMLInputElement>(null);
  const isClub = kind === "Club";

  const save = useMutation({
    mutationFn: () => {
      const body = {
        name, description, category: isClub ? category : null, contact: isClub ? contact || null : null,
        visibility: isClub ? null : visibility, imageId: logo.id,
      };
      if (initial) {
        return call(api.PUT("/api/communities/{id}", { params: { path: { id: initial.community.id } }, body }));
      }
      return isClub ? call(api.POST("/api/communities/clubs", { body })) : call(api.POST("/api/communities/groups", { body }));
    },
    onSuccess: onDone,
  });

  const pick = async (f: File | undefined) => {
    if (!f) return;
    setUploading(true);
    setError(null);
    try { const r = await uploadLogo(f); setLogo({ id: r.imageId, url: r.url }); } catch (e) { setError(e); } finally { setUploading(false); }
  };

  return (
    <form className="form" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
      <div className="c-logo-row">
        <CommunityAvatar name={name || "?"} url={logo.url} size={64} />
        <input ref={file} type="file" accept="image/*" hidden onChange={(e) => void pick(e.target.files?.[0])} />
        <Button type="button" variant="secondary" size="small" loading={uploading} onClick={() => file.current?.click()}>
          {logo.url ? "Changer" : isClub ? "Ajouter un logo" : "Ajouter une image"}
        </Button>
        {logo.url && <button type="button" className="btn-link small" onClick={() => setLogo({ id: null, url: null })}>Retirer</button>}
      </div>
      <label className="field"><span>Nom</span>
        <input required minLength={3} maxLength={80} value={name} onChange={(e) => setName(e.target.value)} placeholder={isClub ? "Ex. : Club Robotique FSM" : "Ex. : Révisions Analyse 1"} /></label>
      <label className="field"><span>Description</span>
        <textarea required rows={4} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} /></label>
      {isClub ? (
        <>
          <fieldset className="field c-fieldset"><legend>Catégorie</legend>
            <div className="chips">
              {CLUB_CATEGORIES.map(([k, l]) => <button key={k} type="button" className="chip" aria-pressed={category === k} onClick={() => setCategory(k)}>{l}</button>)}
            </div>
          </fieldset>
          <label className="field"><span>Contact (e-mail, page, téléphone)</span>
            <input maxLength={200} value={contact} onChange={(e) => setContact(e.target.value)} /></label>
        </>
      ) : (
        <fieldset className="field c-fieldset"><legend>Type de groupe</legend>
          <label className="check"><input type="radio" name="visibility" checked={visibility === "Visible"} onChange={() => setVisibility("Visible")} />
            <span><strong>Visible</strong> : trouvable par recherche, on peut demander à rejoindre. Seuls les membres voient le contenu.</span></label>
          <label className="check"><input type="radio" name="visibility" checked={visibility === "Secret"} onChange={() => setVisibility("Secret")} />
            <span><strong>Secret</strong> : introuvable, uniquement sur invitation.</span></label>
        </fieldset>
      )}
      <ErrorAlert error={error ?? save.error} />
      <div className="actions">
        <Button type="submit" disabled={uploading || (isClub && !category)} loading={save.isPending}>
          {initial ? "Enregistrer" : isClub ? "Envoyer la demande" : "Créer le groupe"}
        </Button>
      </div>
      {isClub && !initial && <p className="hint">L'administration valide chaque club. Tant que la demande n'est pas validée, le club n'est pas visible.</p>}
    </form>
  );
}

export function NewCommunityPage({ kind }: { kind: CommunityKind }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const verified = useVerified();
  const requests = useQuery({ queryKey: ["communities", "requests"], queryFn: () => call(api.GET("/api/communities/clubs/requests")), enabled: kind === "Club" && verified });
  return (
    <main className="page page-narrow-md">
      <p className="home-date"><Link to={kind === "Club" ? "/clubs" : "/groupes"}>{kind === "Club" ? "Clubs" : "Groupes"}</Link></p>
      <h1>{kind === "Club" ? "Demander la création d'un club" : "Créer un groupe"}</h1>
      {!verified ? <Gate /> : (
        <>
          {requests.data && requests.data.length > 0 && (
            <section className="card c-requests">
              <h2>Mes demandes</h2>
              <ul>{requests.data.map((r) => (
                <li key={r.community.id}><strong>{r.community.name}</strong> · {r.community.status === "EnAttente" ? "en attente de validation" : `refusée${r.statusReason ? ` : ${r.statusReason}` : ""}`}</li>
              ))}</ul>
            </section>
          )}
          <div className="card">
            <CommunityForm kind={kind} onDone={(d) => {
              void queryClient.invalidateQueries({ queryKey: ["communities"] });
              navigate(communityPath(d.community), { replace: true });
            }} />
          </div>
        </>
      )}
    </main>
  );
}

/** Publication seule (lien du fil) : publication et commentaires. */
export function PostPage() {
  const { id = "" } = useParams();
  const post = useQuery({ queryKey: ["posts", "detail", id], queryFn: () => call(api.GET("/api/posts/{id}", { params: { path: { id } } })), retry: false });
  if (post.isPending) return <main className="page"><Loading /></main>;
  if (post.isError) return <main className="page">{isForbidden(post.error) ? <Gate /> : <><ErrorAlert error={post.error} /><Link to="/">Retour au fil</Link></>}</main>;
  return (
    <main className="page page-narrow-md">
      <p className="home-date"><Link to={communityPath({ kind: post.data.post.communityKind, slug: post.data.post.communitySlug })}>{post.data.post.communityName}</Link></p>
      <PostCard dto={post.data} post={post.data.post} />
      <PostActions dto={post.data} />
      <PostComments postId={id} />
    </main>
  );
}

/** Supprimer / signaler une publication. */
export function PostActions({ dto, onChange }: { dto: import("./communities").PostDto; onChange?: () => void }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [reporting, setReporting] = useState(false);
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/posts/{id}", { params: { path: { id: dto.post.id } } })),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ["posts"] }); void queryClient.invalidateQueries({ queryKey: ["feed"] }); onChange ? onChange() : navigate(-1); },
  });
  const report = useMutation({
    mutationFn: (v: { reason: import("../api/client").Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/posts/{id}/reports", { params: { path: { id: dto.post.id } }, body: v })),
    onSuccess: () => { setReporting(false); void queryClient.invalidateQueries({ queryKey: ["posts"] }); },
  });
  if (!dto.canDelete && !dto.canReport && !dto.reportedByMe) return null;
  return (
    <div className="p-actions">
      {dto.canDelete && <button type="button" className="btn-link small" onClick={() => confirm("Supprimer cette publication ?") && remove.mutate()}><Icon name="trash" size={14} /> Supprimer</button>}
      {dto.canReport && !reporting && !report.isSuccess && <button type="button" className="btn-link small report-link" onClick={() => setReporting(true)}><Icon name="flag" size={14} /> Signaler</button>}
      {(dto.reportedByMe || report.isSuccess) && <span className="muted small">Signalement transmis.</span>}
      {reporting && <ReportBox title="Signaler cette publication" pending={report.isPending} error={report.error} onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />}
      <ErrorAlert error={remove.error} />
    </div>
  );
}

