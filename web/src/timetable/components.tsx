import "./timetable.css";
import type { ReactNode } from "react";
import { Link } from "react-router";
import { Spinner } from "../components/ui";
import { formatDayMonth, kindLabels, type MyTimetable, type Session } from "./timetable";

/**
 * Une séance dans une liste chronologique : heure alignée à gauche, matière en gras,
 * salle · type · enseignant en gris dessous. Aucune couleur par matière ni par type.
 */
export function SessionRow({ session, state, note }: {
  session: Session;
  state?: "past" | "current";
  /** Ligne d'état (ex : « En cours · fin dans 25 min »). */
  note?: string;
}) {
  const details = [
    session.rooms.length > 0 ? session.rooms.join(", ") : "Salle non indiquée",
    session.kind ? kindLabels[session.kind] ?? session.kind : null,
    session.teachers.join(", ") || null,
  ].filter(Boolean);
  const extra = [
    session.subgroup,
    session.weeks !== "All" ? `Semaine ${session.weeks} seulement` : null,
    session.sharedWithClasses > 1 ? `Commun à ${session.sharedWithClasses} classes` : null,
  ].filter(Boolean);

  return (
    <article className={`session${state ? ` is-${state}` : ""}`} aria-current={state === "current" ? "time" : undefined}>
      <div className="session-time">
        <time>{session.start}</time>
        <time>{session.end}</time>
      </div>
      <div className="session-body">
        {note && <p className="session-note">{note}</p>}
        <h3 className="session-subject">{session.subject}</h3>
        <p className="session-meta">{details.join(" · ")}</p>
        {extra.length > 0 && <p className="session-meta">{extra.join(" · ")}</p>}
      </div>
    </article>
  );
}

/** Message clair quand il n'y a pas d'emploi du temps à afficher (jamais une page vide). */
export function TimetableStatusMessage({ data, onGoToWeek }: { data: MyTimetable; onGoToWeek?: (monday: string) => void }) {
  switch (data.status) {
    case "not_applicable":
      return (
        <Empty title="L'emploi du temps enseignant arrivera bientôt">
          Pour l'instant, l'emploi du temps est disponible pour les classes d'étudiants.
        </Empty>
      );
    case "no_group":
      return (
        <Empty title="Choisis ta classe">
          Ton emploi du temps s'affichera dès que ta classe sera enregistrée.
          <Link className="btn" to="/classe">Choisir ma classe</Link>
        </Empty>
      );
    case "not_synced":
      if (data.syncInProgress) {
        return (
          <Empty title="Récupération de l'emploi du temps">
            Ton emploi du temps est en train d'être récupéré sur EduPage. La page se met à jour toute seule.
            <Spinner />
          </Empty>
        );
      }
      return data.autoFetchStopped ? (
        <Empty title="Emploi du temps indisponible">
          EduPage ne répond pas depuis plus de 24 heures. L'emploi du temps sera récupéré lors de la prochaine
          synchronisation de la faculté.
        </Empty>
      ) : (
        <Empty title="EduPage ne répond pas pour le moment">
          Un nouvel essai est fait automatiquement. La page se mettra à jour dès que l'emploi du temps sera récupéré.
          <Spinner />
        </Empty>
      );
    case "no_sessions":
      return (
        <Empty title="Aucun cours trouvé">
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
        <Empty title="Pas d'emploi du temps EduPage pour cette période">
          Examens ou vacances : aucun cours n'est publié pour cette semaine
          {info?.validFrom && info.validTo ? ` (emploi du temps valable du ${formatDayMonth(info.validFrom)} au ${formatDayMonth(info.validTo)})` : ""}.
          {target && onGoToWeek && (
            <button type="button" className="btn btn-secondary" onClick={() => onGoToWeek(target)}>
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

function Empty({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="tt-empty">
      <h2>{title}</h2>
      <div className="tt-empty-body">{children}</div>
    </section>
  );
}
