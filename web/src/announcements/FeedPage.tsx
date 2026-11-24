import "../network/network.css";
import { DueSoonCard } from "../classroom/CoursesPages";
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link, useLocation, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { Icon, type IconName } from "../components/Icon";
import { PersonAvatar } from "../components/Social";
import { categoryLabel, communityPath, followerCount } from "../communities/communities";
import { CommunityAvatar, PostCard } from "../communities/components";
import { Alert, Button, ErrorAlert } from "../components/ui";
import { roleLabels, UNIVERSITY_DOMAIN } from "../format";
import { NowSummary, useTodayHeading } from "../timetable/NowSummary";
import { formatLongDay } from "../timetable/timetable";
import { roomPath, statusMessage, useRoomsEnabled } from "../timetable/rooms";
import { NetworkComposerPrompt, NetworkPostCard } from "../network/posts";
import { Suggestions } from "../network/NetworkPage";
import { useMyProfile } from "../network/network";
import { canPublish, CATEGORIES, type AnnouncementCategory, type FeedFilter } from "./announcements";
import { AnnouncementCard, ResourceGroupRow, VerifyGate } from "./components";
import { SkeletonCard, SkeletonFeed } from "../components/Feedback";

const FILTERS: [FeedFilter, string][] = [["Tout", "Tout"], ["Reseau", "Réseau"], ["Annonces", "Annonces"], ["Ressources", "Ressources"], ["Communautes", "Clubs & groupes"]];

/**
 * Accueil façon réseau social.
 * - Mobile (usage principal) : une colonne. « Aujourd'hui » (cours du moment), « Ma classe » (délégué), zone de
 *   publication, filtres, puis le fil.
 * - Ordinateur : 3 colonnes. À gauche la carte profil et ses raccourcis ; au centre la publication et le fil ;
 *   à droite « Aujourd'hui », « Ma classe » et « Clubs à découvrir ».
 */
export function FeedPage() {
  const user = useMe();
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const student = isStudent(user);
  const verified = !student || user.isVerified;

  return (
    <main className="page page-home">
      <h1 className="sr-only">Fil d'actualité</h1>
      <div className="home-grid">
        <aside className="home-left" aria-label="Mon profil"><HomeProfileCard /></aside>

        <aside className="home-right" aria-label="Aujourd'hui">
          {student && <TodayCard />}
          {student && <DueSoonCard />}
          {user.role === "Delegue" && user.isVerified && <DelegateCard />}
          {/* Téléphone : seulement « Aujourd'hui » au-dessus du fil (le reste est dans Réseau et le menu). */}
          <div className="home-extras">
            <FreeRoomsCard />
            {verified && <Suggestions compact />}
            {verified && <DiscoverClubs />}
          </div>
        </aside>

        <section className="home-center" aria-label="Fil d'actualité">
          {notice && <Alert kind="success">{notice}</Alert>}
          {verified && <NetworkComposerPrompt />}
          {verified && canPublish(user) && <PublishPrompt />}
          {verified ? <Feed /> : (
            <VerifyGate title="Vérifie ton compte pour voir le fil">
              Les annonces de ta classe et les nouvelles ressources de ta promo sont réservées aux comptes vérifiés.
              Confirme ton adresse @{UNIVERSITY_DOMAIN} ou demande à ton délégué.
            </VerifyGate>
          )}
        </section>
      </div>
    </main>
  );
}

/** Colonne de gauche : bannière, initiales, nom, classe, puis raccourcis. */
function HomeProfileCard() {
  const user = useMe();
  const name = `${user.firstName} ${user.lastName}`;
  const verified = !isStudent(user) || user.isVerified;
  const me = useMyProfile();
  const p = me.data;
  const links: [string, IconName, string, boolean][] = [
    ["/reseau", "group", "Mon réseau", verified],
    ["/clubs", "ribbon", "Mes clubs", verified],
    ["/groupes", "users", "Mes groupes", verified],
    ["/ressources/mes-depots", "book", "Mes dépôts", verified],
    ["/delegue", "shield", "Ma classe", user.role === "Delegue" && user.isVerified],
    ["/annonces/mes-annonces", "feed", "Mes annonces", verified && canPublish(user)],
  ];
  return (
    <section className="home-profile">
      <div className="home-profile-banner" aria-hidden style={p?.bannerSmallUrl ? { backgroundImage: `url("${p.bannerSmallUrl}")` } : undefined} />
      <Link to={p ? `/membres/${p.handle}` : "/parametres"} className="home-profile-id">
        <PersonAvatar name={name} url={p?.avatarSmallUrl} size={64} />
        <strong>{name}</strong>
        <span className="muted small">{p?.classLabel ?? user.group?.fullName ?? roleLabels[user.role]}</span>
        {p?.connectionCount != null && <span className="home-profile-count">{p.connectionCount} connexion{p.connectionCount > 1 ? "s" : ""}</span>}
      </Link>
      <nav className="home-shortcuts" aria-label="Raccourcis">
        {links.filter(([, , , show]) => show).map(([to, icon, label]) => (
          <Link key={to} to={to}><Icon name={icon} size={18} /> {label}</Link>
        ))}
        {!verified && <Link to="/verification"><Icon name="shield" size={18} /> Vérifier mon compte</Link>}
      </nav>
    </section>
  );
}

/** « Aujourd'hui » : date, semaine A / B et cours du moment. */
function TodayCard() {
  const heading = useTodayHeading();
  return (
    <section className="side-card" aria-label="Aujourd'hui">
      <h2 className="side-title">
        <span>{formatLongDay(heading.date)}</span>
        {heading.parity && <span className="week-chip">Semaine {heading.parity}</span>}
      </h2>
      <NowSummary />
    </section>
  );
}

/** « Salles libres maintenant » : 3 salles (les plus longtemps libres), seulement si le flag est actif. */
function FreeRoomsCard() {
  const enabled = useRoomsEnabled();
  const now = useQuery({ queryKey: ["rooms", "now"], queryFn: () => call(api.GET("/api/rooms/now")), enabled, refetchInterval: 60_000 });
  if (!enabled) return null;
  const d = now.data;
  const message = d && statusMessage(d.status, d.period?.start, d.closureLabel);
  return (
    <section className="side-card side-rooms" aria-label="Salles libres maintenant">
      <h2 className="side-title"><span>Salles libres maintenant</span>{d?.period && <span className="muted small">{d.period.start} – {d.period.end}</span>}</h2>
      {now.isPending ? <p className="muted small">Chargement…</p>
        : !d ? <p className="muted small">Indisponible pour le moment.</p>
        : message ? <p className="muted small">{message.title}.</p>
        : d.rooms.length === 0 ? <p className="muted small">Aucune salle libre sur ce créneau.</p>
        : (
          <ul className="side-rooms-list">
            {d.rooms.slice(0, 3).map((r) => (
              <li key={r.room.key}>
                <Link to={roomPath(r.room.key, true)}>
                  <span className="i-avatar" style={{ width: 32, height: 32 }}><Icon name="door" size={16} /></span>
                  <strong>{r.room.name}</strong>
                  <span className="side-rooms-until">{r.freeUntil ? `jusqu’à ${r.freeUntil}` : "toute la journée"}</span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      <Link to="/salles" className="side-more">Voir tout <Icon name="arrowRight" size={16} /></Link>
    </section>
  );
}

/** Zone « Publier… » en haut du fil (comptes qui peuvent publier une annonce). */
function PublishPrompt() {
  const user = useMe();
  return (
    <div className="publish-prompt">
      <PersonAvatar name={`${user.firstName} ${user.lastName}`} size={40} />
      <Link to="/annonces/nouvelle" className="publish-input">Publier une annonce pour ta classe…</Link>
    </div>
  );
}

/** Clubs que je ne suis pas encore (3 au plus), pour découvrir. */
function DiscoverClubs() {
  const clubs = useQuery({ queryKey: ["communities", "clubs", "", null], queryFn: () => call(api.GET("/api/communities/clubs", { params: { query: {} } })), retry: false });
  const list = (clubs.data?.items ?? []).filter((c) => !c.iFollow && c.myMembership === "Aucun" && c.myRole === "Aucun").slice(0, 3);
  if (list.length === 0) return null;
  return (
    <section className="side-card side-discover" aria-label="Clubs à découvrir">
      <h2 className="side-title"><span>Clubs à découvrir</span></h2>
      <ul>
        {list.map((c) => (
          <li key={c.id}>
            <Link to={communityPath(c)}>
              <CommunityAvatar name={c.name} url={c.imageUrl} size={40} />
              <span><strong>{c.name}</strong><span className="muted small">{categoryLabel(c.category)} · {followerCount(c.followerCount)}</span></span>
            </Link>
          </li>
        ))}
      </ul>
      <Link to="/clubs" className="side-more">Voir tous les clubs <Icon name="arrowRight" size={16} /></Link>
    </section>
  );
}

/** Délégué : ce qui attend une action dans sa classe (comptes à valider, contenus à modérer). */
function DelegateCard() {
  const pending = useQuery({ queryKey: ["delegate", "pending"], queryFn: () => call(api.GET("/api/delegate/students", { params: { query: { verified: false } } })) });
  const resources = useQuery({ queryKey: ["resources", "moderation"], queryFn: () => call(api.GET("/api/resources/moderation")) });
  const comments = useQuery({ queryKey: ["interactions", "queue", "Announcements", ""], queryFn: () => call(api.GET("/api/interactions/comments/queue", { params: { query: { module: "Announcements" } } })) });
  const toValidate = pending.data?.length ?? 0;
  const toModerate = (resources.data?.length ?? 0) + (comments.data?.length ?? 0);
  return (
    <section className="side-card class-card" aria-label="Ma classe">
      <h2 className="side-title"><span>Ma classe</span></h2>
      <Link to="/delegue" className="class-row">
        <span>Comptes à valider</span><strong className={toValidate ? "has-count" : undefined}>{pending.isPending ? "…" : toValidate}</strong>
      </Link>
      <Link to="/moderation" className="class-row">
        <span>Contenus à modérer</span><strong className={toModerate ? "has-count" : undefined}>{resources.isPending || comments.isPending ? "…" : toModerate}</strong>
      </Link>
      <Link to="/annonces/mes-annonces" className="class-row"><span>Mes annonces</span><Icon name="chevronRight" size={16} /></Link>
    </section>
  );
}

function Feed() {
  const queryClient = useQueryClient();
  const [params, setParams] = useSearchParams();
  const filter = (params.get("type") as FeedFilter | null) ?? "Tout";
  const category = (params.get("categorie") as AnnouncementCategory | null) ?? null;
  const [since, setSince] = useState<string | null>(null);

  // Visite enregistrée d'abord : « Nouveau » se calcule par rapport à la visite précédente, et le compteur retombe à zéro.
  const seen = useMutation({
    mutationFn: () => call(api.POST("/api/feed/seen")),
    onSuccess: (r) => {
      setSince(r.previousSeenAt);
      queryClient.setQueryData(["feed", "unread"], { count: 0 });
    },
    onError: () => setSince(new Date(Date.now() - 7 * 86_400_000).toISOString()),
  });
  const { mutate } = seen;
  useEffect(() => mutate(), [mutate]);

  const feed = useInfiniteQuery({
    queryKey: ["feed", filter, category, since],
    enabled: since !== null,
    initialPageParam: null as string | null,
    queryFn: ({ pageParam }) => call(api.GET("/api/feed", {
      params: { query: { type: filter, category: category ?? undefined, cursor: pageParam ?? undefined, since: since ?? undefined } },
    })),
    getNextPageParam: (last) => last.nextCursor ?? null,
    retry: false,
  });

  const sentinel = useRef<HTMLDivElement>(null);
  const { hasNextPage, isFetchingNextPage, fetchNextPage } = feed;
  useEffect(() => {
    const el = sentinel.current;
    if (!el || !hasNextPage) return;
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((e) => e.isIntersecting) && !isFetchingNextPage) void fetchNextPage();
    }, { rootMargin: "400px" });
    observer.observe(el);
    return () => observer.disconnect();
  }, [hasNextPage, isFetchingNextPage, fetchNextPage]);

  const setFilter = (next: FeedFilter) => setParams(next === "Tout" || !next ? {} : { type: next }, { replace: true });
  const setCategory = (next: AnnouncementCategory | null) =>
    setParams(next ? { type: "Annonces", categorie: next } : { type: "Annonces" }, { replace: true });

  const nextPageError = feed.isFetchNextPageError ? feed.error : null;
  const pages = feed.data?.pages ?? [];
  const pinned = pages[0]?.pinned ?? [];
  const items = pages.flatMap((p) => p.items);
  const hasClass = pages[0]?.hasClass ?? true;

  return (
    <>
      <div className="feed-filters">
        <div className="chips chips-scroll" role="group" aria-label="Afficher">
          {FILTERS.map(([key, label]) => (
            <button key={key} type="button" className="chip" aria-pressed={filter === key} onClick={() => setFilter(key)}>{label}</button>
          ))}
        </div>
        {filter === "Annonces" && (
          <div className="chips chips-scroll" role="group" aria-label="Catégorie">
            <button type="button" className="chip" aria-pressed={category === null} onClick={() => setCategory(null)}>Toutes</button>
            {CATEGORIES.map(([key, label]) => (
              <button key={key} type="button" className="chip" aria-pressed={category === key} onClick={() => setCategory(key)}>{label}</button>
            ))}
          </div>
        )}
      </div>

      {feed.isPending ? <SkeletonFeed label="Chargement du fil" /> : feed.isError ? (
        <ErrorAlert error={feed.error} />
      ) : (
        <>
          {pinned.length > 0 && (
            <section className="feed-pinned" aria-label="Annonces épinglées">
              <h2 className="feed-section-title"><Icon name="pin" size={16} /> Épinglées</h2>
              <div className="feed-list">{pinned.map((a) => <AnnouncementCard key={a.id} a={a} isNew={a.isNew} />)}</div>
            </section>
          )}

          {items.length === 0 && pinned.length === 0 ? (
            <p className="feed-empty">
              {filter === "Reseau" ? "Les publications de tes connexions et celles partagées avec toute la FSM apparaîtront ici."
                : filter === "Communautes" ? "Suis des clubs ou rejoins des groupes pour voir leurs publications ici."
                : filter === "Ressources" && !hasClass ? "Les nouvelles ressources s'affichent pour les étudiants, selon leur filière et leur niveau."
                : category ? "Aucune annonce dans cette catégorie pour l'instant."
                  : "Rien de neuf pour l'instant. Les annonces de ta classe et les nouvelles ressources de ta promo apparaîtront ici."}
            </p>
          ) : (
            <div className="feed-list">
              {items.map((item) => item.announcement
                ? <AnnouncementCard key={`a-${item.announcement.id}`} a={item.announcement} isNew={item.isNew} />
                : item.post ? <PostCard key={`p-${item.post.id}`} post={item.post} />
                  : item.networkPost ? <NetworkPostCard key={`n-${item.networkPost.id}`} post={item.networkPost} />
                  : item.resources ? <ResourceGroupRow key={`r-${item.resources.subjectKey}-${item.resources.day}`} item={item} />
                    : null /* type d'élément inconnu (version plus récente de l'API) : ignoré */)}
            </div>
          )}

          <div ref={sentinel} className="feed-more">
            {feed.isFetchingNextPage ? <div className="feed-next"><SkeletonCard /></div>
              : feed.hasNextPage ? <Button variant="secondary" onClick={() => void feed.fetchNextPage()}>Afficher plus</Button>
                : items.length > 0 && <Link to="/annonces/expirees" className="muted small">Voir les annonces expirées</Link>}
          </div>
          <ErrorAlert error={nextPageError} />
        </>
      )}
    </>
  );
}
