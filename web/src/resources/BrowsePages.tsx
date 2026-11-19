import { useEffect, useState } from "react";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { Link, useParams, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { useCurrentUser } from "../auth/session";
import { groupTreeQuery } from "../components/GroupPicker";
import { Icon } from "../components/Icon";
import { ErrorAlert } from "../components/ui";
import { SkeletonGrid, SkeletonRows } from "../components/Feedback";
import { BackLink, IconAvatar } from "../components/Social";
import { ResourceRow, ScopePicker, TypeFilter, VerifyGate } from "./components";
import { isForbidden, levelLabel, useCatalog, type ResourceType } from "./resources";

/** Filière / niveau dans l'URL (?filiere=LSI&niveau=1), sinon ceux de ma classe. */
function useScope() {
  const [params, setParams] = useSearchParams();
  const program = params.get("filiere");
  const level = params.get("niveau") ? Number(params.get("niveau")) : null;
  const set = (next: Record<string, string | null>) => {
    const merged = new URLSearchParams(params);
    for (const [k, v] of Object.entries(next)) if (v === null || v === "") merged.delete(k); else merged.set(k, v);
    setParams(merged, { replace: true });
  };
  return { program, level, params, set };
}

function useDebounced<T>(value: T, delay = 300) {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay);
    return () => clearTimeout(timer);
  }, [value, delay]);
  return debounced;
}

/** Ressources : matières de ma filière / mon niveau, recherche, ajouts récents. */
export function ResourcesHomePage() {
  const user = useCurrentUser();
  const scope = useScope();
  // Enseignant, admin (pas de classe) : première filière de la liste tant qu'aucune n'est choisie.
  const needsDefault = !user.group && !scope.program;
  const tree = useQuery({ ...groupTreeQuery, enabled: needsDefault });
  const fallback = needsDefault ? tree.data?.programs[0] : undefined;
  const catalog = useCatalog(scope.program ?? fallback?.program, scope.level ?? fallback?.levels[0]?.level, !needsDefault || !!fallback);
  const [changing, setChanging] = useState(false);
  const [text, setText] = useState(scope.params.get("q") ?? "");
  const q = useDebounced(text.trim());

  const program = catalog.data?.program;
  const level = catalog.data?.level;
  const results = useQuery({
    queryKey: ["resources", "list", program, level, q],
    queryFn: () => call(api.GET("/api/resources", { params: { query: { program, level, q: q || undefined } } })),
    enabled: !!program,
    placeholderData: keepPreviousData,
  });

  useEffect(() => { scope.set({ q: q || null }); /* eslint-disable-next-line react-hooks/exhaustive-deps */ }, [q]);

  if (catalog.isPending) return <main className="page page-wide-md"><SkeletonGrid count={6} /></main>;
  if (catalog.isError) {
    return <main className="page">{isForbidden(catalog.error) ? <VerifyGate /> : <ErrorAlert error={catalog.error} />}</main>;
  }

  const data = catalog.data;
  const moderator = user.role === "Admin" || (user.role === "Delegue" && user.isVerified);

  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <p className="home-date">{data.program} · {levelLabel(data.level)}
            <button type="button" className="btn-link small" onClick={() => setChanging(!changing)}>{changing ? "Fermer" : "Changer"}</button>
          </p>
          <h1>Ressources</h1>
          <p className="muted">Cours, résumés, TD, TP et examens partagés pour réviser.</p>
        </div>
        <div className="actions">
          {data.canDeposit && <Link className="btn" to={`/ressources/deposer?filiere=${data.program}&niveau=${data.level}`}><Icon name="plus" size={18} /> Déposer</Link>}
          <Link className="btn btn-secondary" to="/ressources/mes-depots">Mes dépôts</Link>
          {moderator && <Link className="btn btn-secondary" to="/moderation">Modération</Link>}
        </div>
      </header>

      {changing && (
        <ScopePicker program={data.program} level={data.level}
          onChange={(p, l) => scope.set({ filiere: p, niveau: String(l) })} />
      )}

      <label className="res-search">
        <Icon name="search" size={18} />
        <input type="search" value={text} onChange={(e) => setText(e.target.value)}
          placeholder={`Rechercher en ${data.program} ${data.level} : titre, matière, description…`} aria-label="Rechercher une ressource" />
      </label>

      {q ? (
        <section className="res-section">
          <h2>{results.data ? `${results.data.total} résultat${results.data.total > 1 ? "s" : ""}` : "Recherche…"}</h2>
          {results.data?.items.length === 0 && <p className="res-empty">Aucune ressource ne correspond. Essaie un autre mot.</p>}
          <div className="res-list">{results.data?.items.map((i) => <ResourceRow key={i.id} item={i} showSubject />)}</div>
        </section>
      ) : (
        <>
          <section className="res-section">
            <h2>Matières</h2>
            {data.subjects.length === 0 ? (
              <p className="res-empty">Aucune matière dans l'emploi du temps de ce niveau pour l'instant.</p>
            ) : (
              <SubjectList subjects={data.subjects} program={data.program} level={data.level} />
            )}
          </section>

          <section className="res-section">
            <h2>Ajoutées récemment</h2>
            {results.isPending ? <SkeletonRows count={3} /> : results.data?.items.length === 0 ? (
              <p className="res-empty">Personne n'a encore rien déposé ici. Sois le premier !</p>
            ) : (
              <div className="res-list">{results.data?.items.slice(0, 6).map((i) => <ResourceRow key={i.id} item={i} showSubject />)}</div>
            )}
          </section>
        </>
      )}
    </main>
  );
}

/** Ressources d'une matière : filtre par type, tri par date ou par téléchargements. */
export function SubjectPage() {
  const { subject = "" } = useParams();
  const scope = useScope();
  const type = (scope.params.get("type") as ResourceType | null) ?? null;
  const sort = scope.params.get("tri") === "telechargements" ? "downloads" : "recent";
  const [page, setPage] = useState(1);
  const catalog = useCatalog(scope.program, scope.level);
  const program = catalog.data?.program;
  const level = catalog.data?.level;

  const list = useQuery({
    queryKey: ["resources", "subject", program, level, subject, type, sort, page],
    queryFn: () => call(api.GET("/api/resources", { params: { query: { program, level, subject, type: type ?? undefined, sort, page } } })),
    enabled: !!program,
    placeholderData: keepPreviousData,
  });

  if (catalog.isError) {
    return <main className="page">{isForbidden(catalog.error) ? <VerifyGate /> : <ErrorAlert error={catalog.error} />}</main>;
  }

  const name = catalog.data?.subjects.find((s) => s.key === subject)?.name ?? list.data?.items[0]?.subjectName ?? "Matière";
  const totalPages = list.data ? Math.max(1, Math.ceil(list.data.total / list.data.pageSize)) : 1;

  return (
    <main className="page page-wide-md">
      <BackLink to={`/ressources?filiere=${program ?? ""}&niveau=${level ?? ""}`}>Ressources</BackLink>
      <header className="res-head">
        <div>
          <p className="home-date">{program} · {level ? levelLabel(level) : ""}</p>
          <h1>{name}</h1>
        </div>
        {catalog.data?.canDeposit && (
          <Link className="btn" to={`/ressources/deposer?filiere=${program}&niveau=${level}&matiere=${subject}`}><Icon name="plus" size={18} /> Déposer</Link>
        )}
      </header>

      <div className="res-toolbar">
        <TypeFilter value={type} onChange={(t) => { setPage(1); scope.set({ type: t }); }} />
        <div className="tabs" role="group" aria-label="Tri">
          <button type="button" aria-pressed={sort === "recent"} onClick={() => scope.set({ tri: null })}>Récents</button>
          <button type="button" aria-pressed={sort === "downloads"} onClick={() => scope.set({ tri: "telechargements" })}>Plus téléchargés</button>
        </div>
      </div>

      {list.isPending ? <SkeletonRows count={4} /> : list.isError ? <ErrorAlert error={list.error} /> : list.data.items.length === 0 ? (
        <div className="empty-state">
          <IconAvatar icon="book" size={52} />
          <strong>Aucune ressource{type ? " de ce type" : ""} pour l'instant</strong>
          <p className="muted small">Un cours, un résumé ou un TD corrigé ? Partage-le avec ta promo.</p>
          {catalog.data?.canDeposit && <Link className="btn" to={`/ressources/deposer?filiere=${program}&niveau=${level}&matiere=${subject}`}><Icon name="plus" size={18} /> Déposer la première</Link>}
        </div>
      ) : (
        <>
          <div className="res-list">{list.data.items.map((i) => <ResourceRow key={i.id} item={i} />)}</div>
          {totalPages > 1 && (
            <div className="pagination">
              <button type="button" className="btn btn-secondary btn-small" disabled={page <= 1} onClick={() => setPage(page - 1)}>Précédentes</button>
              <span className="muted small">Page {page} / {totalPages}</span>
              <button type="button" className="btn btn-secondary btn-small" disabled={page >= totalPages} onClick={() => setPage(page + 1)}>Suivantes</button>
            </div>
          )}
        </>
      )}
    </main>
  );
}

/**
 * Matières : celles qui ont des ressources en cartes (nombre bien visible), les autres repliées dans
 * « Autres matières », pour ne pas noyer l'essentiel sous des « Aucune ressource ».
 */
function SubjectList({ subjects, program, level }: { subjects: { key: string; name: string; resourceCount: number; inTimetable: boolean }[]; program: string; level: number }) {
  const href = (key: string) => `/ressources/matiere/${key}?filiere=${program}&niveau=${level}`;
  const full = subjects.filter((s) => s.resourceCount > 0).sort((a, b) => b.resourceCount - a.resourceCount);
  const empty = subjects.filter((s) => s.resourceCount === 0);
  return (
    <div className="subjects">
      {full.length > 0 ? (
        <div className="subject-grid">
          {full.map((s) => (
            <Link key={s.key} className="subject-card" to={href(s.key)}>
              <IconAvatar icon="book" size={40} />
              <span className="subject-main">
                <strong>{s.name}</strong>
                <span className="muted small">{s.resourceCount} ressource{s.resourceCount > 1 ? "s" : ""}{!s.inTimetable && " · semestre précédent"}</span>
              </span>
              <Icon name="chevronRight" size={18} />
            </Link>
          ))}
        </div>
      ) : (
        <p className="res-empty">Aucune ressource pour l'instant dans ce niveau : choisis une matière et dépose la première.</p>
      )}
      {empty.length > 0 && (
        <details className="subject-more" open={full.length === 0}>
          <summary>Autres matières ({empty.length}) · pas encore de ressource</summary>
          <div className="subject-chips">
            {empty.map((s) => <Link key={s.key} className="chip subject-chip" to={href(s.key)}>{s.name}</Link>)}
          </div>
        </details>
      )}
    </div>
  );
}
