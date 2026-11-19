import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link, useLocation, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { isStudent } from "../auth/session";
import { useMe } from "../auth/useMe";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert, Loading } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";
import { NowSummary, useTodayHeading } from "../timetable/NowSummary";
import { formatLongDay } from "../timetable/timetable";
import { canPublish, CATEGORIES, type AnnouncementCategory, type FeedFilter } from "./announcements";
import { AnnouncementCard, ResourceGroupRow, VerifyGate } from "./components";
import { PostCard } from "../communities/components";

const FILTERS: [FeedFilter, string][] = [["Tout", "Tout"], ["Annonces", "Annonces"], ["Ressources", "Ressources"], ["Communautes", "Clubs & groupes"]];

/**
 * Accueil = fil d'actualité. En haut, le cours du moment ; ensuite les annonces épinglées (3 au plus),
 * puis annonces et nouvelles ressources mélangées par date, chargées au défilement.
 */
export function FeedPage() {
  const user = useMe();
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const heading = useTodayHeading();
  const student = isStudent(user);
  const verified = !student || user.isVerified;

  return (
    <main className="page page-wide page-feed">
      <header className="home-head">
        <p className="home-date">
          {formatLongDay(heading.date)}
          {student && heading.parity && <span className="week-chip">Semaine {heading.parity}</span>}
        </p>
        <h1>Salut {user.firstName}</h1>
      </header>
      {notice && <Alert kind="success">{notice}</Alert>}

      <div className="feed-layout">
        <aside className="feed-aside">
          {student && <NowSummary />}
          {verified && canPublish(user) && (
            <div className="feed-actions">
              <Link className="btn btn-block" to="/annonces/nouvelle"><Icon name="plus" size={18} /> Publier une annonce</Link>
              {user.role !== "Delegue" && <Link className="btn btn-secondary btn-block" to="/annonces/mes-annonces">Mes annonces</Link>}
            </div>
          )}
          {user.role === "Delegue" && user.isVerified && <DelegateCard />}
        </aside>

        <section className="feed-main" aria-label="Fil d'actualité">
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

/** Délégué : ce qui attend une action dans sa classe (comptes à valider, contenus à modérer). */
function DelegateCard() {
  const pending = useQuery({ queryKey: ["delegate", "pending"], queryFn: () => call(api.GET("/api/delegate/students", { params: { query: { verified: false } } })) });
  const resources = useQuery({ queryKey: ["resources", "moderation"], queryFn: () => call(api.GET("/api/resources/moderation")) });
  const comments = useQuery({ queryKey: ["moderation", "comments"], queryFn: () => call(api.GET("/api/moderation/comments")) });
  const toValidate = pending.data?.length ?? 0;
  const toModerate = (resources.data?.length ?? 0) + (comments.data?.length ?? 0);
  return (
    <section className="class-card" aria-label="Ma classe">
      <h2>Ma classe</h2>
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
        <div className="tabs" role="group" aria-label="Afficher">
          {FILTERS.map(([key, label]) => (
            <button key={key} type="button" aria-pressed={filter === key} onClick={() => setFilter(key)}>{label}</button>
          ))}
        </div>
        {filter === "Annonces" && (
          <div className="chips" role="group" aria-label="Catégorie">
            <button type="button" className="chip" aria-pressed={category === null} onClick={() => setCategory(null)}>Toutes</button>
            {CATEGORIES.map(([key, label]) => (
              <button key={key} type="button" className="chip" aria-pressed={category === key} onClick={() => setCategory(key)}>{label}</button>
            ))}
          </div>
        )}
      </div>

      {feed.isPending ? <Loading label="Chargement du fil…" /> : feed.isError ? (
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
              {filter === "Communautes" ? "Suis des clubs ou rejoins des groupes pour voir leurs publications ici."
                : filter === "Ressources" && !hasClass ? "Les nouvelles ressources s'affichent pour les étudiants, selon leur filière et leur niveau."
                : category ? "Aucune annonce dans cette catégorie pour l'instant."
                  : "Rien de neuf pour l'instant. Les annonces de ta classe et les nouvelles ressources de ta promo apparaîtront ici."}
            </p>
          ) : (
            <div className="feed-list">
              {items.map((item) => item.announcement
                ? <AnnouncementCard key={`a-${item.announcement.id}`} a={item.announcement} isNew={item.isNew} />
                : item.post ? <PostCard key={`p-${item.post.id}`} post={item.post} />
                  : item.resources ? <ResourceGroupRow key={`r-${item.resources.subjectKey}-${item.resources.day}`} item={item} />
                    : null /* type d'élément inconnu (version plus récente de l'API) : ignoré */)}
            </div>
          )}

          <div ref={sentinel} className="feed-more">
            {feed.isFetchingNextPage ? <Loading label="Chargement…" />
              : feed.hasNextPage ? <Button variant="secondary" onClick={() => void feed.fetchNextPage()}>Afficher plus</Button>
                : items.length > 0 && <Link to="/annonces/expirees" className="muted small">Voir les annonces expirées</Link>}
          </div>
          <ErrorAlert error={nextPageError} />
        </>
      )}
    </>
  );
}
