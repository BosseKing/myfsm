import type { ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { api, call } from "../api/client";
import { PersonAvatar } from "../components/Social";
import { Suggestions } from "../network/NetworkPage";
import { formatRelative, type FeedItem } from "./announcements";
import { plainText } from "./markdown";

type Row = { key: string; to: string; title: string; meta: string; thumb: string | null; author: string; avatar: string | null };

/** Élément du fil → ligne compacte (titre ou début du texte, auteur, date, vignette). */
function toRow(item: FeedItem): Row | null {
  if (item.announcement) {
    const a = item.announcement;
    return { key: `a-${a.id}`, to: `/annonces/${a.id}`, title: a.title, meta: `${a.authorName} · ${formatRelative(a.createdAt)}`, thumb: null, author: a.authorName, avatar: null };
  }
  if (item.post) {
    const p = item.post;
    return {
      key: `p-${p.id}`, to: `/publications/${p.id}`, title: plainText(p.body) || (p.event ? "Événement" : p.communityName),
      meta: `${p.communityName} · ${formatRelative(p.createdAt)}`, thumb: p.images[0]?.url ?? null, author: p.communityName, avatar: p.communityImageUrl,
    };
  }
  if (item.networkPost) {
    const p = item.networkPost;
    return {
      key: `n-${p.id}`, to: `/reseau/publications/${p.id}`, title: plainText(p.body) || "Publication",
      meta: `${p.author.name} · ${formatRelative(p.createdAt)}`, thumb: p.images[0]?.url ?? null, author: p.author.name, avatar: p.author.avatarUrl,
    };
  }
  return null;
}

/**
 * Colonne à droite d'une publication (comme une vidéo YouTube) : d'autres publications du fil, puis des
 * personnes à connaître. Sur téléphone, elle passe sous les commentaires.
 */
export function PostAside({ currentKey, children }: { currentKey: string; children?: ReactNode }) {
  const feed = useQuery({
    queryKey: ["feed", "aside"],
    queryFn: () => call(api.GET("/api/feed", { params: { query: { type: "Tout" } } })),
    staleTime: 60_000,
  });
  const rows = (feed.data?.items ?? []).map(toRow).filter((r): r is Row => !!r && r.key !== currentKey).slice(0, 8);

  return (
    <aside className="detail-aside post-aside" aria-label="À lire aussi">
      {children}
      {rows.length > 0 && (
        <section className="side-card">
          <h2 className="side-title"><span>Autres publications</span></h2>
          <ul className="more-posts">
            {rows.map((r) => (
              <li key={r.key}>
                <Link to={r.to} className="more-post">
                  {r.thumb ? <img src={r.thumb} alt="" loading="lazy" /> : <PersonAvatar name={r.author} url={r.avatar} size={40} />}
                  <span>
                    <strong>{r.title}</strong>
                    <span className="muted small">{r.meta}</span>
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        </section>
      )}
      <Suggestions compact />
    </aside>
  );
}
