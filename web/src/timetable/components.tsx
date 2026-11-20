import "./timetable.css";
import type { ReactNode } from "react";
import { Link } from "react-router";
import { Icon } from "../components/Icon";
import { Spinner } from "../components/ui";
import { formatDayMonth, kindLabels, type MyTimetable, type Session } from "./timetable";
import { roomPath, useRoomLinks } from "./rooms";

/** Type de cours → couleur (règle fixe dans tout le site) : Cours = violet, TD = corail, TP = menthe, autre = bleu. */
export const kindKey = (kind: string | null | undefined) =>
  kind === "CR" ? "cr" : kind === "TD" ? "td" : kind === "TP" ? "tp" : "other";

export function KindPill({ kind }: { kind: string | null | undefined }) {
  return <span className={`kind kind-${kindKey(kind)}`}>{kind ? kindLabels[kind] ?? kind : "Séance"}</span>;
}

export type SessionState = "past" | "current" | undefined;

/**
 * Carte d'une séance, uniforme pour tous les types : fond de carte, matière, salle, enseignant.
 * Seule la pastille du type (Cours, TD, TP) est en couleur. En cours : contour d'accent et progression ;
 * passée : texte atténué (jamais transparente).
 */
export function SessionCard({ session, state, note, progress, compact }: {
  session: Session; state?: SessionState; note?: string; progress?: number; compact?: boolean;
}) {
  const extra = compact ? [] : [
    session.subgroup,
    session.weeks !== "All" ? `Semaine ${session.weeks}` : null,
    !compact && session.sharedWithClasses > 1 ? `Commun à ${session.sharedWithClasses} classes` : null,
  ].filter(Boolean) as string[];
  const links = useRoomLinks();
  const rooms = session.rooms.length > 0 ? session.rooms.join(", ") : "Salle non indiquée";
  const roomNodes = session.rooms.length > 0 && links
    ? session.rooms.map((r, i) => <span key={r}>{i > 0 && ", "}<Link className="tt-room-link" to={roomPath(r)} onClick={(e) => e.stopPropagation()}>{r}</Link></span>)
    : rooms;
  return (
    <article className={`tt-card kind-bg-${kindKey(session.kind)}${compact ? ` is-compact${session.endPeriod > session.startPeriod ? " is-tall" : ""}` : ""}${state ? ` is-${state}` : ""}`}
      aria-current={state === "current" ? "time" : undefined} title={compact ? [session.subject, `${session.start} – ${session.end}`, rooms, session.teachers.join(", ")].filter(Boolean).join(" · ") : undefined}>
      {note && <p className="tt-card-note"><span className="live-dot" aria-hidden /> {note}</p>}
      {compact ? (
        <>
          <h3>{session.subject}</h3>
          <p className="tt-card-meta"><KindPill kind={session.kind} /><span>{[rooms, session.subgroup, session.weeks !== "All" ? `Sem. ${session.weeks}` : null, session.endPeriod > session.startPeriod ? null : session.teachers.join(", ")].filter(Boolean).join(" · ")}</span></p>
          {session.endPeriod > session.startPeriod && session.teachers.length > 0 && <p className="tt-card-teacher">{session.teachers.join(", ")}</p>}
        </>
      ) : (<>
      <div className="tt-card-top">
        <h3>{session.subject}</h3>
        <KindPill kind={session.kind} />
      </div>
        <p className="tt-card-meta">
          <span><Icon name="pin" size={14} /> {roomNodes}</span>
          {session.teachers.length > 0 && <span><Icon name="user" size={14} /> {session.teachers.join(", ")}</span>}
        </p>
      </>)}
      {extra.length > 0 && <p className="tt-card-tags">{extra.map((x) => <span key={x}>{x}</span>)}</p>}
      {progress !== undefined && <span className="tt-progress" aria-hidden><span style={{ width: `${Math.round(progress * 100)}%` }} /></span>}
    </article>
  );
}

/** Message clair quand il n'y a pas d'emploi du temps à afficher (jamais une page vide). */
export function TimetableStatusMessage({ data, onGoToWeek }: { data: MyTimetable; onGoToWeek?: (monday: string) => void }) {
  switch (data.status) {
    case "not_applicable":
      return (
        <Empty tone="violet" title="L'emploi du temps enseignant arrive bientôt">
          Pour l'instant, l'emploi du temps est disponible pour les classes d'étudiants.
        </Empty>
      );
    case "no_group":
      return (
        <Empty tone="mint" title="Choisis ta classe">
          Ton emploi du temps s'affichera dès que ta classe sera enregistrée.
          <Link className="btn" to="/classe">Choisir ma classe</Link>
        </Empty>
      );
    case "not_synced":
      if (data.syncInProgress) {
        return (
          <Empty tone="sky" title="Récupération de ton emploi du temps…">
            Il arrive d'EduPage, la page se met à jour toute seule.
            <Spinner />
          </Empty>
        );
      }
      return data.autoFetchStopped ? (
        <Empty tone="sun" title="Emploi du temps indisponible">
          EduPage ne répond pas depuis plus de 24 heures. Il sera récupéré lors de la prochaine synchronisation de la faculté.
        </Empty>
      ) : (
        <Empty tone="sun" title="EduPage ne répond pas pour le moment">
          Nouvel essai automatique : la page se mettra à jour dès que l'emploi du temps sera récupéré.
          <Spinner />
        </Empty>
      );
    case "no_sessions":
      return (
        <Empty tone="sky" title="Aucun cours trouvé">
          Aucun cours pour {data.group?.fullName ?? "ta classe"} dans l'emploi du temps EduPage actuel
          {data.timetable ? ` (${data.timetable.label})` : ""}.
        </Empty>
      );
    case "out_of_period": {
      const info = data.timetable;
      const monday = data.week?.monday ?? "";
      const before = info && monday < info.firstWeek;
      const target = before ? info?.firstWeek : info?.lastWeek;
      return (
        <Empty tone="coral" title="Pas de cours publié pour cette période">
          Examens ou vacances : rien sur EduPage pour cette semaine
          {info?.validFrom && info.validTo ? ` (emploi du temps valable du ${formatDayMonth(info.validFrom)} au ${formatDayMonth(info.validTo)})` : ""}.
          {target && onGoToWeek && (
            <button type="button" className="btn" onClick={() => onGoToWeek(target)}>
              {before ? `Aller à la première semaine (${formatDayMonth(target)})` : `Aller à la dernière semaine (${formatDayMonth(target)})`}
            </button>
          )}
        </Empty>
      );
    }
    default:
      return null;
  }
}

function Empty({ tone, title, children }: { tone: "violet" | "mint" | "sky" | "sun" | "coral"; title: string; children: ReactNode }) {
  return (
    <section className={`tt-empty tone-${tone}`}>
      <span className="tt-empty-mark" aria-hidden><Icon name="calendar" size={26} /></span>
      <h2>{title}</h2>
      <div className="tt-empty-body">{children}</div>
    </section>
  );
}
