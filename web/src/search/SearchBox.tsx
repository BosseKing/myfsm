import "./search.css";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useEffect, useId, useMemo, useRef, useState, type KeyboardEvent, type ReactNode } from "react";
import { createPortal } from "react-dom";
import { useLocation, useNavigate } from "react-router";
import { api, call } from "../api/client";
import { ApiError } from "../api/errors";
import { useCurrentUser } from "../auth/session";
import { CommunityAvatar } from "../communities/components";
import { Icon } from "../components/Icon";
import { IconAvatar, PersonAvatar } from "../components/Social";
import {
  addRecent, clearRecent, highlight, MIN_LENGTH, PEOPLE_MIN_LENGTH, removeRecent, resultsPath, typeIcon, typeLabel,
  useDebounced, useRecent, type SearchHit, type SearchResponse, type SearchType,
} from "./search";

/** Terme recherché en gras dans un texte. */
export function Highlight({ text, q }: { text: string; q: string }) {
  return <>{highlight(text, q).map((p, i) => (p.match ? <mark key={i} className="sr-mark">{p.text}</mark> : <span key={i}>{p.text}</span>))}</>;
}

/** Visuel d'un résultat : photo ronde (personne), logo carré (club ou groupe), sinon icône du type. */
export function HitVisual({ hit, size = 36 }: { hit: SearchHit; size?: number }) {
  if (hit.type === "Personnes") return <PersonAvatar name={hit.title} url={hit.imageUrl} size={size} />;
  if (hit.type === "Communautes") return <CommunityAvatar name={hit.title} url={hit.imageUrl} size={size} />;
  if (hit.type === "Publications") return <PersonAvatar name={hit.title} url={hit.imageUrl} size={size} />;
  return <IconAvatar icon={typeIcon(hit.type)} size={size} />;
}

/** Message d'une réponse de recherche (accès limité, personnes masquées…). */
export function searchNotes(r: SearchResponse | undefined, q: string): string[] {
  if (!r) return [];
  const notes: string[] = [];
  if (r.limited) notes.push("Vérifie ton compte pour chercher des personnes, des clubs, des ressources, des annonces et des publications.");
  if (r.peopleTooShort && q.trim().length >= MIN_LENGTH) notes.push(`Personnes : tape au moins ${PEOPLE_MIN_LENGTH} caractères.`);
  if (r.peopleLimited) notes.push("Trop de recherches de personnes cette heure-ci : les personnes sont masquées pour le moment. Les autres résultats restent disponibles.");
  if (r.peopleCapped) notes.push("100 personnes au plus par recherche : précise le nom pour trouver la bonne personne.");
  return notes;
}

export const searchErrorMessage = (e: unknown) =>
  e instanceof ApiError && e.status === 429 ? "Trop de recherches en une minute : patiente un instant." : "La recherche n'a pas abouti. Réessaie.";

type Option = { key: string; label: string; run: () => void; render: (active: boolean) => ReactNode };

/**
 * Recherche de l'en-tête. Ordinateur : champ avec un panneau de suggestions (récentes quand le champ est vide,
 * résultats groupés par type à partir de 2 caractères, après 250 ms). Mobile : la loupe ouvre une recherche plein
 * écran. Clavier : ↑ ↓ pour se déplacer, Entrée pour ouvrir, Échap pour fermer.
 */
export function HeaderSearch() {
  const user = useCurrentUser();
  const navigate = useNavigate();
  const location = useLocation();
  const [q, setQ] = useState("");
  const [open, setOpen] = useState(false);
  const [mobile, setMobile] = useState(false);
  const [active, setActive] = useState(-1);
  const root = useRef<HTMLDivElement>(null);
  const input = useRef<HTMLInputElement>(null);
  const listId = useId();
  const recent = useRecent(user.id);
  const debounced = useDebounced(q.trim());
  const enabled = debounced.length >= MIN_LENGTH;

  const suggest = useQuery({
    queryKey: ["search", "suggest", debounced],
    queryFn: () => call(api.POST("/api/search/suggest", { body: { q: debounced } })),
    enabled: enabled && (open || mobile),
    placeholderData: keepPreviousData,
    staleTime: 30_000,
    retry: false,
  });

  // Fermeture au changement de page et au clic à l'extérieur.
  useEffect(() => { setOpen(false); setMobile(false); }, [location.pathname, location.search]);
  useEffect(() => {
    if (!open) return;
    const close = (e: MouseEvent) => { if (root.current && !root.current.contains(e.target as Node)) setOpen(false); };
    document.addEventListener("mousedown", close);
    return () => document.removeEventListener("mousedown", close);
  }, [open]);
  useEffect(() => setActive(-1), [debounced, open]);

  const go = (url: string, text = q) => { addRecent(user.id, text); setOpen(false); setMobile(false); input.current?.blur(); navigate(url); };
  const submit = () => { if (q.trim().length >= MIN_LENGTH) go(resultsPath(q)); };

  const typing = q.trim().length >= MIN_LENGTH;
  const data = typing && enabled ? suggest.data : undefined;
  const options = useMemo<Option[]>(() => {
    if (!typing) {
      return recent.map((r) => ({
        key: `r-${r}`, label: r, run: () => go(resultsPath(r), r),
        render: (on) => (
          <div className={`hs-option hs-recent${on ? " is-active" : ""}`}>
            <Icon name="clock" size={16} /><span className="hs-recent-text">{r}</span>
            <button type="button" className="icon-btn hs-recent-remove" aria-label={`Effacer « ${r} »`}
              onMouseDown={(e) => e.preventDefault()} onClick={(e) => { e.stopPropagation(); removeRecent(user.id, r); }}><Icon name="x" size={14} /></button>
          </div>
        ),
      }));
    }
    const list: Option[] = [];
    for (const g of data?.groups ?? []) {
      for (const hit of g.items) {
        list.push({
          key: `${g.type}-${hit.id}`, label: hit.title, run: () => go(hit.url),
          render: (on) => (
            <div className={`hs-option${on ? " is-active" : ""}`}>
              <HitVisual hit={hit} size={32} />
              <span className="hs-option-main">
                <span className="hs-option-title"><span className="hs-title-text"><Highlight text={hit.title} q={q} /></span>{hit.badge && <span className="badge">{hit.badge}</span>}</span>
                {hit.subtitle && <span className="hs-option-sub">{hit.subtitle}</span>}
              </span>
            </div>
          ),
        });
      }
      if (g.hasMore) {
        list.push({
          key: `${g.type}-more`, label: `Voir tout : ${typeLabel(g.type)}`, run: () => go(resultsPath(q, g.type)),
          render: (on) => <div className={`hs-option hs-more${on ? " is-active" : ""}`}>Voir tout · {typeLabel(g.type)} <Icon name="arrowRight" size={14} /></div>,
        });
      }
    }
    list.push({
      key: "all", label: `Voir tous les résultats pour « ${q.trim()} »`, run: submit,
      render: (on) => <div className={`hs-option hs-all${on ? " is-active" : ""}`}><Icon name="search" size={16} /> Voir tous les résultats pour « {q.trim()} »</div>,
    });
    return list;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [typing, recent, data, q]);

  const onKey = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === "ArrowDown") { e.preventDefault(); setOpen(true); setActive((a) => Math.min(options.length - 1, a + 1)); }
    else if (e.key === "ArrowUp") { e.preventDefault(); setActive((a) => Math.max(-1, a - 1)); }
    else if (e.key === "Enter") { e.preventDefault(); if (active >= 0 && options[active]) options[active].run(); else submit(); }
    else if (e.key === "Escape") { if (mobile) setMobile(false); else { setOpen(false); input.current?.blur(); } }
  };

  // Les options cliquables et leurs groupes (titres de type entre les résultats).
  const panel = (
    <div className="hs-panel" id={listId} role="listbox" aria-label="Suggestions">
      {!typing ? (
        recent.length > 0 ? (
          <>
            <div className="hs-head"><span>Recherches récentes</span>
              <button type="button" className="btn-link small" onMouseDown={(e) => e.preventDefault()} onClick={() => clearRecent(user.id)}>Tout effacer</button></div>
            {options.map((o, i) => <div key={o.key} id={`${listId}-${i}`} role="option" aria-selected={i === active} onMouseDown={(e) => e.preventDefault()} onClick={o.run}>{o.render(i === active)}</div>)}
          </>
        ) : <p className="hs-empty">Personnes, clubs, ressources, annonces, publications, salles…</p>
      ) : suggest.isError ? <p className="hs-empty">{searchErrorMessage(suggest.error)}</p>
        : !data ? <p className="hs-empty">Recherche…</p>
          : (
            <>
              {searchNotes(data, q).map((n) => <p key={n} className="hs-note"><Icon name="alert" size={14} /> {n}</p>)}
              {data.groups.length === 0 && <p className="hs-empty">Aucun résultat pour « {q.trim()} ».</p>}
              <SuggestionGroups data={data} options={options} active={active} listId={listId} />
            </>
          )}
    </div>
  );

  return (
    <>
      <div ref={root} className="hs">
        <label className="header-search">
          <Icon name="search" size={18} />
          <input ref={input} type="search" placeholder="Rechercher" aria-label="Rechercher" autoComplete="off" maxLength={100}
            role="combobox" aria-expanded={open} aria-controls={listId} aria-autocomplete="list"
            aria-activedescendant={active >= 0 ? `${listId}-${active}` : undefined}
            value={q} onChange={(e) => { setQ(e.target.value); setOpen(true); }} onFocus={() => setOpen(true)} onKeyDown={onKey} />
        </label>
        {open && !mobile && panel}
      </div>
      <button type="button" className="icon-btn hs-mobile-btn" aria-label="Rechercher" onClick={() => setMobile(true)}><Icon name="search" size={22} /></button>
      {mobile && createPortal(
        <div className="hs-overlay" role="dialog" aria-label="Rechercher">
          <div className="hs-overlay-head">
            <button type="button" className="icon-btn" aria-label="Fermer la recherche" onClick={() => setMobile(false)}><Icon name="arrowLeft" size={20} /></button>
            <label className="header-search hs-overlay-input">
              <Icon name="search" size={18} />
              <input type="search" placeholder="Rechercher" aria-label="Rechercher" autoComplete="off" maxLength={100} autoFocus
                value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={onKey} enterKeyHint="search" />
            </label>
          </div>
          {panel}
        </div>,
        document.body,
      )}
    </>
  );
}

/** Résultats groupés par type, avec l'option active (clavier) mise en évidence. */
function SuggestionGroups({ data, options, active, listId }: { data: SearchResponse; options: Option[]; active: number; listId: string }) {
  let index = 0;
  return (
    <>
      {data.groups.map((g) => {
        const count = g.items.length + (g.hasMore ? 1 : 0);
        const start = index;
        index += count;
        if (count === 0) return null;
        return (
          <div key={g.type} className="hs-group" role="group" aria-label={typeLabel(g.type)}>
            <div className="hs-head"><span><Icon name={typeIcon(g.type as SearchType)} size={14} /> {typeLabel(g.type)}</span></div>
            {options.slice(start, start + count).map((o, i) => (
              <div key={o.key} id={`${listId}-${start + i}`} role="option" aria-selected={start + i === active} onMouseDown={(e) => e.preventDefault()} onClick={o.run}>{o.render(start + i === active)}</div>
            ))}
          </div>
        );
      })}
      {options.length > 0 && (
        <div id={`${listId}-${options.length - 1}`} role="option" aria-selected={options.length - 1 === active} onMouseDown={(e) => e.preventDefault()} onClick={options[options.length - 1]!.run}>
          {options[options.length - 1]!.render(options.length - 1 === active)}
        </div>
      )}
    </>
  );
}
