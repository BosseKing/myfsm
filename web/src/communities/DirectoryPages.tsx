import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, NavLink, useNavigate, useParams, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { VerifyGate } from "../announcements/components";
import { Icon } from "../components/Icon";
import { Button, ErrorAlert } from "../components/ui";
import { isForbidden } from "../resources/resources";
import {
  CLUB_CATEGORIES, communityPath, uploadLogo,
  type ClubCategory, type CommunityDetail, type CommunityKind, type CommunitySummary,
} from "./communities";
import { ChoiceCard, FormPage, FormSection, SubmitBar } from "../components/Form";
import { Alert } from "../components/ui";
import { toast } from "../components/Feedback";
import { CommunityAvatar, CommunityCard, CommunityStrip, PostComments, PostItem } from "./components";
import { BackLink } from "../components/Social";
import { confirmAction } from "../components/Feedback";
import { SkeletonFeed, SkeletonGrid } from "../components/Feedback";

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
      <CommunityTabs />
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
              <CommunityStrip items={mine.data} />
            </section>
          )}
          <section className="res-section">
            <h2>Tous les clubs</h2>
            <div className="c-toolbar">
              <label className="res-search">
                <Icon name="search" size={18} />
                <input type="search" placeholder="Rechercher un club" aria-label="Rechercher un club" value={text} onChange={(e) => setText(e.target.value)} />
              </label>
              <div className="chips chips-scroll" role="group" aria-label="Catégorie">
                <button type="button" className="chip" aria-pressed={category === null} onClick={() => setParams({}, { replace: true })}>Toutes</button>
                {CLUB_CATEGORIES.map(([k, l]) => (
                  <button key={k} type="button" className="chip" aria-pressed={category === k} onClick={() => setParams({ categorie: k ?? "" }, { replace: true })}>{l}</button>
                ))}
              </div>
            </div>
            {list.isPending ? <SkeletonGrid /> : list.isError ? <ErrorAlert error={list.error} /> : list.data.items.length === 0 ? (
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
      <CommunityTabs />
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
                      <button type="button" className="btn-link small" onClick={() => void confirmAction({ title: "Ne plus jamais recevoir d'invitation de ce groupe ?", danger: true }).then((ok) => { if (ok) respond.mutate({ id: inv.group.id, action: "ignore" }); })}>Ignorer ce groupe</button>
                    </span>
                  </div>
                ))}
              </div>
              <ErrorAlert error={respond.error} />
            </section>
          )}
          <section className="res-section">
            <h2>Mes groupes</h2>
            {mine.isPending ? <SkeletonGrid count={2} /> : mine.isError ? <ErrorAlert error={mine.error} /> : mine.data.length === 0 ? (
              <p className="res-empty">Tu ne fais partie d'aucun groupe. Crée-en un ou rejoins un groupe visible.</p>
            ) : <CommunityStrip items={mine.data} />}
          </section>
          <section className="res-section">
            <h2>Trouver un groupe</h2>
            <label className="res-search">
              <Icon name="search" size={18} />
              <input type="search" placeholder="Nom du groupe" aria-label="Rechercher un groupe" value={text} onChange={(e) => setText(e.target.value)} />
            </label>
            <p className="muted small c-hint">Les groupes secrets n'apparaissent jamais ici : on y entre seulement sur invitation.</p>
            {search.isPending ? <SkeletonGrid count={2} /> : search.isError ? <ErrorAlert error={search.error} /> : search.data.length === 0 ? (
              <p className="res-empty">Aucun groupe visible ne correspond.</p>
            ) : <div className="c-grid">{search.data.map((c) => <CommunityCard key={c.id} c={c} />)}</div>}
          </section>
        </>
      )}
    </main>
  );
}

/**
 * Formulaire commun : demande de club, création de groupe, modification.
 * En page (création) : sections numérotées, aperçu de la carte de l'annuaire, barre d'envoi.
 * Intégré (Gérer → Paramètres) : mêmes sections, sans en-tête de page.
 */
export function CommunityForm({ kind, initial, onDone, page, above }: {
  kind: CommunityKind; initial?: CommunityDetail; onDone: (d: CommunityDetail) => void;
  page?: { back: { to: string; label: string }; title: string }; above?: ReactNode;
}) {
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
    onSuccess: (d) => { toast(initial ? "Modifications enregistrées." : isClub ? "Demande envoyée à l'administration." : "Groupe créé."); onDone(d); },
  });

  const pick = async (f: File | undefined) => {
    if (!f) return;
    setUploading(true);
    setError(null);
    try { const r = await uploadLogo(f); setLogo({ id: r.imageId, url: r.url }); } catch (e) { setError(e); } finally { setUploading(false); }
  };

  const reason = name.trim().length < 3 ? "Donne un nom (3 caractères au moins)."
    : !description.trim() ? "Ajoute une description."
      : isClub && !category ? "Choisis une catégorie."
        : uploading ? "Envoi de l'image en cours…" : null;

  const form = (
    <form className="form-main" onSubmit={(e) => { e.preventDefault(); if (!reason) save.mutate(); }}>
      {above}
      <FormSection step={1} title="Identité" hint={isClub ? "Le nom doit être unique (majuscules et accents ignorés)." : undefined}>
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
          <textarea required rows={4} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)}
            placeholder={isClub ? "Activités, rythme des rencontres, à qui s'adresse le club…" : "But du groupe, qui peut le rejoindre…"} /></label>
      </FormSection>

      {isClub ? (
        <FormSection step={2} title="Catégorie et contact">
          <div className="chips">
            {CLUB_CATEGORIES.map(([k, l]) => <button key={k} type="button" className="chip" aria-pressed={category === k} onClick={() => setCategory(k)}>{l}</button>)}
          </div>
          <label className="field"><span>Contact (e-mail, page, téléphone)</span>
            <input maxLength={200} value={contact} onChange={(e) => setContact(e.target.value)} placeholder="Facultatif" /></label>
        </FormSection>
      ) : (
        <FormSection step={2} title="Type de groupe" hint="Dans tous les cas, seuls les membres voient le contenu.">
          <div className="choice-grid">
            <ChoiceCard type="radio" name="visibility" checked={visibility === "Visible"} onChange={() => setVisibility("Visible")}
              title="Visible" description="Trouvable par recherche ; on peut demander à le rejoindre." />
            <ChoiceCard type="radio" name="visibility" checked={visibility === "Secret"} onChange={() => setVisibility("Secret")}
              title="Secret" description="Introuvable : on y entre uniquement sur invitation." />
          </div>
        </FormSection>
      )}

      {isClub && !initial && <Alert kind="info">L'administration valide chaque club. Tant que la demande n'est pas validée, le club n'est pas visible.</Alert>}
      <ErrorAlert error={error ?? save.error} />
      <SubmitBar reason={reason}>
        {page && <Link className="btn btn-secondary" to={page.back.to}>Annuler</Link>}
        <Button type="submit" disabled={reason !== null} loading={save.isPending}>
          {initial ? "Enregistrer" : isClub ? "Envoyer la demande" : "Créer le groupe"}
        </Button>
      </SubmitBar>
    </form>
  );

  if (!page) return form;
  const preview: CommunitySummary = {
    id: "apercu", kind, slug: "apercu", name: name.trim() || (isClub ? "Nom du club" : "Nom du groupe"), shortDescription: description.trim() || "La description apparaîtra ici.",
    imageUrl: logo.url, category: isClub ? category : null, visibility: isClub ? null : visibility, status: isClub ? "EnAttente" : "Actif",
    followerCount: 0, memberCount: 1, iFollow: false, myMembership: "Confirme", myRole: "Responsable",
  } as CommunitySummary;
  return <FormPage back={page.back} title={page.title} preview={<CommunityCard c={preview} />}>{form}</FormPage>;
}

export function NewCommunityPage({ kind }: { kind: CommunityKind }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const verified = useVerified();
  const requests = useQuery({ queryKey: ["communities", "requests"], queryFn: () => call(api.GET("/api/communities/clubs/requests")), enabled: kind === "Club" && verified });
  const back = kind === "Club" ? { to: "/clubs", label: "Clubs" } : { to: "/groupes", label: "Groupes" };
  const title = kind === "Club" ? "Demander la création d'un club" : "Créer un groupe";
  if (!verified) return <main className="page"><BackLink to={back.to}>{back.label}</BackLink><h1>{title}</h1><Gate /></main>;
  return (
    <CommunityForm kind={kind} page={{ back, title }}
      above={requests.data && requests.data.length > 0 && (
        <FormSection title="Mes demandes">
          <ul className="c-request-list">{requests.data.map((r) => (
            <li key={r.community.id}><strong>{r.community.name}</strong>
              <span className={`badge${r.community.status === "EnAttente" ? " badge-warning" : " badge-danger"}`}>{r.community.status === "EnAttente" ? "En attente" : "Refusée"}</span>
              {r.community.status !== "EnAttente" && r.statusReason && <span className="muted small">{r.statusReason}</span>}
            </li>
          ))}</ul>
        </FormSection>
      )}
      onDone={(d) => {
        void queryClient.invalidateQueries({ queryKey: ["communities"] });
        navigate(communityPath(d.community), { replace: true });
      }} />
  );
}

/** Publication seule (lien du fil) : publication et commentaires. */
export function PostPage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const post = useQuery({ queryKey: ["posts", "detail", id], queryFn: () => call(api.GET("/api/posts/{id}", { params: { path: { id } } })), retry: false });
  if (post.isPending) return <main className="page page-detail"><SkeletonFeed count={1} /></main>;
  if (post.isError) return <main className="page"><BackLink to="/">Fil</BackLink>{isForbidden(post.error) ? <Gate /> : <ErrorAlert error={post.error} />}</main>;
  const p = post.data.post;
  const path = communityPath({ kind: p.communityKind, slug: p.communitySlug });
  return (
    <main className="page page-detail">
      <BackLink to={path}>{p.communityName}</BackLink>
      <h1 className="sr-only">Publication de {p.communityName}</h1>
      <div className="detail-layout">
        <div className="detail-main">
          <PostItem dto={post.data} onDeleted={() => navigate(-1)} />
          <PostComments postId={id} />
        </div>
        <aside className="detail-aside">
          <Link to={path} className="info-card info-community">
            <CommunityAvatar name={p.communityName} url={p.communityImageUrl} size={56} />
            <span><strong>{p.communityName}</strong><span className="muted small">{p.communityKind === "Club" ? "Club" : "Groupe"} · voir la page</span></span>
          </Link>
        </aside>
      </div>
    </main>
  );
}

/** Onglet « Communauté » de l'en-tête : Clubs | Groupes. */
function CommunityTabs() {
  return (
    <nav className="sub-tabs" aria-label="Communauté">
      <NavLink to="/clubs">Clubs</NavLink>
      <NavLink to="/groupes">Groupes</NavLink>
    </nav>
  );
}
