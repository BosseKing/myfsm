import "./timetable.css";
import type { ReactNode } from "react";
import { Link } from "react-router";
import { Spinner } from "../components/ui";
import { formatDayMonth, kindLabels, type MyTimetable, type Session } from "./timetable";

/** Une séance : horaire, matière, type, salle, enseignant(s), sous-groupe, cours commun. */
export function SessionCard({ session, state, children }: {
  session: Session;
  state?: "past" | "current" | "next";
  children?: ReactNode;
}) {
  const kind = session.kind ?? "other";
  return (
    <article className={`session session-${kind.toLowerCase()} ${state ? `session-${state}` : ""}`}>
      <div className="session-time">
        <b>{session.start}</b>
        <span>{session.end}</span>
      </div>
      <div className="session-body">
        <div className="session-title">
          <h3>{session.subject}</h3>
          {session.kind && <span className={`kind kind-${kind.toLowerCase()}`}>{kindLabels[session.kind] ?? session.kind}</span>}
        </div>
        <p className="session-meta">
          {session.rooms.length > 0 ? <span>📍 {session.rooms.join(", ")}</span> : <span className="muted">Salle non indiquée</span>}
          {session.teachers.length > 0 && <span>{session.teachers.join(", ")}</span>}
        </p>
        {(session.subgroup || session.sharedWithClasses > 1 || session.weeks !== "All") && (
          <p className="session-tags">
            {session.subgroup && <span className="tag tag-accent">{session.subgroup}</span>}
            {session.weeks !== "All" && <span className="tag">Semaine {session.weeks} seulement</span>}
            {session.sharedWithClasses > 1 && <span className="tag">Commun à {session.sharedWithClasses} classes</span>}
          </p>
        )}
        {children}
      </div>
    </article>
  );
}

/** Message clair quand il n'y a pas d'emploi du temps à afficher (jamais une page vide). */
export function TimetableStatusMessage({ data, onGoToWeek }: { data: MyTimetable; onGoToWeek?: (monday: string) => void }) {
  switch (data.status) {
    case "not_applicable":
      return (
        <Empty icon="🧑‍🏫" title="L'emploi du temps enseignant arrivera bientôt">
          Pour l'instant, l'emploi du temps est disponible pour les classes d'étudiants.
        </Empty>
      );
    case "no_group":
      return (
        <Empty icon="🎓" title="Choisis ta classe">
          Ton emploi du temps s'affichera dès que ta classe sera enregistrée.
          <Link className="btn" to="/classe">Choisir ma classe</Link>
        </Empty>
      );
    case "not_synced":
      return data.syncInProgress ? (
        <Empty icon="⏳" title="Récupération de l'emploi du temps…">
          Ton emploi du temps est en train d'être récupéré sur EduPage. Ça ne prend que quelques secondes,
          la page se met à jour toute seule.
          <Spinner />
        </Empty>
      ) : (
        <Empty icon="📡" title="EduPage ne répond pas pour le moment">
          Un nouvel essai est fait automatiquement : la page se mettra à jour dès que l'emploi du temps sera récupéré.
          <Spinner />
        </Empty>
      );
    case "no_sessions":
      return (
        <Empty icon="🔍" title="Aucun cours trouvé">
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
        <Empty icon="🏖️" title="Pas d'emploi du temps EduPage pour cette période">
          Examens ou vacances : aucun cours n'est publié pour cette semaine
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

function Empty({ icon, title, children }: { icon: string; title: string; children: ReactNode }) {
  return (
    <section className="card tt-empty">
      <span className="tt-empty-icon" aria-hidden>{icon}</span>
      <h2>{title}</h2>
      <div className="tt-empty-body">{children}</div>
    </section>
  );
}
