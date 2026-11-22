import "./search.css";
import { useInfiniteQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { useCurrentUser } from "../auth/session";
import { EmptyState, SkeletonRows } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Button } from "../components/ui";
import { Highlight, HitVisual, searchErrorMessage, searchNotes } from "./SearchBox";
import { addRecent, MIN_LENGTH, resultsPath, SEARCH_TYPES, typeLabel, type SearchHit, type SearchType } from "./search";

const formatCount = (n?: number | null) => (n == null ? "" : n >= 100 ? "99+" : String(n));
const formatDate = (iso?: string | null) => (iso ? new Date(iso).toLocaleDateString("fr-FR", { day: "numeric", month: "short", year: "numeric" }) : null);

/** Page de résultats /recherche?q=…&type=… : « Tout » (5 par type) ou un type (20 par page), pastilles avec les nombres. */
export function SearchPage() {
  const user = useCurrentUser();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const q = params.get("q") ?? "";
  const type = (params.get("type") as SearchType | null) ?? null;
  const [text, setText] = useState(q);
  useEffect(() => setText(q), [q]);
  const ready = q.trim().length >= MIN_LENGTH;

  const results = useInfiniteQuery({
    queryKey: ["search", "page", q, type],
    enabled: ready,
    initialPageParam: 1,
    queryFn: ({ pageParam }) => call(api.POST("/api/search", { body: { q, type, page: pageParam } })),
    getNextPageParam: (last, pages) => (type && last.groups.find((g) => g.type === type)?.hasMore ? pages.length + 1 : undefined),
    retry: false,
  });

  const first = results.data?.pages[0];
  const totals = new Map((first?.groups ?? []).map((g) => [g.type, g.total ?? g.items.length]));
  const last = results.data?.pages[results.data.pages.length - 1];
  const submit = () => { if (text.trim().length >= MIN_LENGTH) { addRecent(user.id, text); navigate(resultsPath(text, type)); } };

  return (
    <main className="page page-search">
      <form className="sr-form" role="search" onSubmit={(e) => { e.preventDefault(); submit(); }}>
        <label className="room-finder-field">
          <Icon name="search" size={18} />
          <input type="search" value={text} maxLength={100} aria-label="Rechercher" placeholder="Personnes, clubs, ressources, annonces, salles…"
            onChange={(e) => setText(e.target.value)} enterKeyHint="search" />
        </label>
      </form>

      {ready && (
        <div className="chips chips-scroll sr-types" role="group" aria-label="Type de résultats">
          <Link className="chip" aria-pressed={type === null} to={resultsPath(q)} replace>Tout</Link>
          {SEARCH_TYPES.filter(([k]) => totals.has(k) || type === k).map(([k, label]) => (
            <Link key={k} className="chip" aria-pressed={type === k} to={resultsPath(q, k)} replace>
              {label}{totals.get(k) ? <span className="sr-count">{formatCount(totals.get(k))}</span> : null}
            </Link>
          ))}
        </div>
      )}

      {!ready ? <EmptyState icon="search" title="Que cherches-tu ?">Tape au moins 2 caractères (3 pour les personnes).</EmptyState>
        : results.isPending ? <SkeletonRows count={5} />
          : results.isError ? <EmptyState icon="alert" title="Recherche impossible">{searchErrorMessage(results.error)}</EmptyState>
            : (
              <>
                {searchNotes(last, q).map((n) => <p key={n} className="sr-note"><Icon name="alert" size={16} /> {n}</p>)}
                {type === null ? <Overview q={q} pages={results.data.pages[0]!.groups} />
                  : type === "Personnes" && (last?.peopleTooShort || last?.peopleLimited || last?.limited) ? null
                    : <TypeResults q={q} type={type} hits={results.data.pages.flatMap((p) => p.groups.find((g) => g.type === type)?.items ?? [])} />}
                {results.hasNextPage && <div className="sr-more"><Button variant="secondary" loading={results.isFetchingNextPage} onClick={() => void results.fetchNextPage()}>Afficher plus</Button></div>}
              </>
            )}
    </main>
  );
}

function Overview({ q, pages }: { q: string; pages: { type: SearchType; items: SearchHit[]; hasMore: boolean; total?: number | null }[] }) {
  const shown = pages.filter((g) => g.items.length > 0);
  if (shown.length === 0) return <NoResult q={q} />;
  return (
    <div className="sr-sections">
      {shown.map((g) => (
        <section key={g.type} className="sr-section" aria-label={typeLabel(g.type)}>
          <h2 className="sr-section-title">{typeLabel(g.type)}{g.total ? <span className="muted"> · {formatCount(g.total)}</span> : null}</h2>
          <ul className="row-list">{g.items.map((h) => <HitRow key={h.id} hit={h} q={q} />)}</ul>
          {(g.hasMore || (g.total ?? 0) > g.items.length) && (
            <Link className="sr-see-all" to={resultsPath(q, g.type)}>Voir tout · {typeLabel(g.type)} <Icon name="arrowRight" size={14} /></Link>
          )}
        </section>
      ))}
    </div>
  );
}

function TypeResults({ q, type, hits }: { q: string; type: SearchType; hits: SearchHit[] }) {
  if (hits.length === 0) return <NoResult q={q} type={type} />;
  return <ul className="row-list">{hits.map((h) => <HitRow key={h.id} hit={h} q={q} />)}</ul>;
}

function NoResult({ q, type }: { q: string; type?: SearchType }) {
  return (
    <EmptyState icon="search" title={`Aucun résultat pour « ${q} »${type ? ` dans ${typeLabel(type).toLowerCase()}` : ""}`}>
      Vérifie l'orthographe, essaie un mot plus court{type ? " ou un autre filtre" : ""}.
    </EmptyState>
  );
}

function HitRow({ hit, q }: { hit: SearchHit; q: string }) {
  const user = useCurrentUser();
  const date = formatDate(hit.date);
  return (
    <li className="row-item sr-hit">
      <Link to={hit.url} className="sr-hit-link" onClick={() => addRecent(user.id, q)}>
        <HitVisual hit={hit} size={44} />
        <span className="row-main">
          <span className="row-title"><strong><span><Highlight text={hit.title} q={q} /></span></strong>{hit.badge && <span className="badge">{hit.badge}</span>}</span>
          {(hit.subtitle || date) && <span className="row-sub">{[hit.subtitle, date].filter(Boolean).join(" · ")}</span>}
          {hit.excerpt && <span className="sr-excerpt"><Highlight text={hit.excerpt} q={q} /></span>}
        </span>
      </Link>
    </li>
  );
}
