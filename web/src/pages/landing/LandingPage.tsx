import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { groupTreeQuery } from "../../components/GroupPicker";
import todayShot from "../../assets/screens/today-mobile.webp";
import weekShot from "../../assets/screens/week-desktop.webp";
import "./landing.css";

const FEATURES = [
  { title: "Les cours du jour", text: "Le cours en cours et le suivant, avec l'heure, la salle et l'enseignant." },
  { title: "Toute la semaine", text: "Un jour à la fois sur téléphone, toute la semaine sur ordinateur. Semaines A et B incluses." },
  { title: "Toujours à jour", text: "L'emploi du temps vient d'EduPage et se met à jour chaque nuit." },
  { title: "Ta classe en quatre choix", text: "Filière, niveau, TD et TP, avec les noms complets des filières." },
  { title: "Compte vérifié", text: "Un code sur ton adresse universitaire, ou la validation par ton délégué." },
  { title: "Sur ton téléphone", text: "S'installe comme une application. Mode sombre automatique." },
];

/** Page d'accueil publique, sobre : ce que fait l'application, en une phrase et deux captures. */
export function LandingPage() {
  const session = useSession();
  const connected = session.status === "authenticated";
  const tree = useQuery(groupTreeQuery);

  // Chiffres réels, lus dans l'arbre des classes synchronisé avec EduPage.
  const programs = tree.data?.programs ?? [];
  const classCount = programs.reduce(
    (n, p) => n + p.levels.reduce((m, l) => m + l.tds.reduce((k, td) => k + td.tps.length, 0), 0),
    0,
  );

  return (
    <div className="lp">
      <header className="lp-nav">
        <Link to="/accueil" className="brand">myFsm</Link>
        <span className="header-spacer" />
        {connected ? (
          <Link className="btn btn-small" to="/">Mon espace</Link>
        ) : (
          <div className="actions">
            <Link className="btn btn-secondary btn-small" to="/connexion">Connexion</Link>
            <Link className="btn btn-small" to="/inscription">S'inscrire</Link>
          </div>
        )}
      </header>

      <main>
        <section className="lp-hero">
          <p className="muted small">Faculté des Sciences de Monastir</p>
          <h1>L'emploi du temps de ta classe, toujours à jour.</h1>
          <p className="lp-lede">
            myFsm réunit ton emploi du temps, ta classe et ton compte étudiant, à partir des données officielles d'EduPage.
          </p>
          <div className="actions">
            {connected ? (
              <Link className="btn" to="/">Accéder à mon espace</Link>
            ) : (
              <>
                <Link className="btn" to="/inscription">Créer mon compte</Link>
                <Link className="btn btn-secondary" to="/connexion">Se connecter</Link>
              </>
            )}
          </div>
          {classCount > 0 && (
            <p className="muted small tabular">{classCount} classes · {programs.length} filières</p>
          )}
        </section>

        <section className="lp-shots" aria-label="Aperçu de l'application">
          <figure className="lp-shot lp-shot-mobile">
            <img src={todayShot} alt="Page Aujourd'hui sur téléphone : le cours en cours et les cours de la journée" />
          </figure>
          <figure className="lp-shot lp-shot-desktop">
            <img src={weekShot} alt="Vue semaine sur ordinateur : les six jours côte à côte" />
          </figure>
        </section>

        <section className="lp-features">
          {FEATURES.map((f) => (
            <div key={f.title} className="lp-feature">
              <h2>{f.title}</h2>
              <p>{f.text}</p>
            </div>
          ))}
        </section>

        {!connected && (
          <section className="lp-cta">
            <h2>Prêt à commencer ?</h2>
            <p className="muted">L'inscription prend moins d'une minute.</p>
            <Link className="btn" to="/inscription">Créer mon compte</Link>
          </section>
        )}
      </main>

      <footer className="lp-footer">
        <span>myFsm</span>
        <span>Faculté des Sciences de Monastir</span>
      </footer>
    </div>
  );
}
