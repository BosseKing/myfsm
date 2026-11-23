import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { Icon, type IconName } from "../../components/Icon";
import { groupTreeQuery } from "../../components/GroupPicker";
import { UNOFFICIAL, useFsmBranding } from "../../components/branding";
import todayShot from "../../assets/screens/today-mobile.webp";
import "./landing.css";

type Feature = { icon: IconName; tone: string; title: string; text: string };

/** Fonctionnalités disponibles aujourd'hui. */
const AVAILABLE: Feature[] = [
  { icon: "feed", tone: "pink", title: "Le fil de ta classe", text: "Annonces des enseignants, de l'administration et de ton délégué, et nouvelles ressources de ta promo." },
  { icon: "book", tone: "mint", title: "Cours et TD partagés", text: "Résumés, TD, examens corrigés par matière, même en photo depuis ton téléphone." },
  { icon: "shield", tone: "sky", title: "Un réseau vérifié", text: "Un code sur ton adresse @fsm.u-monastir.tn : seuls les étudiants de la fac." },
];

/** Rubriques annoncées : clairement marquées « bientôt », pas encore disponibles. */
const SOON: Feature[] = [
  { icon: "sparkles", tone: "coral", title: "Clubs et événements", text: "Les clubs de la FSM, leurs sorties et les événements du campus." },
  { icon: "chat", tone: "violet", title: "Messages de classe", text: "Un espace pour échanger avec ta classe et ton délégué." },
  { icon: "pin", tone: "sky", title: "Salles libres", text: "Trouver une salle pour réviser entre deux cours." },
];

/** Page d'accueil publique : myFsm, le réseau des étudiants de la FSM. */
export function LandingPage() {
  const session = useSession();
  const connected = session.status === "authenticated";
  const fsm = useFsmBranding();
  const tree = useQuery(groupTreeQuery);

  const programs = tree.data?.programs ?? [];
  const classCount = programs.reduce(
    (n, p) => n + p.levels.reduce((m, l) => m + l.tds.reduce((k, td) => k + td.tps.length, 0), 0),
    0,
  );

  return (
    <div className="lp">
      <header className="lp-nav">
        <Link to="/accueil" className="brand"><img src="/icon.svg" alt="" /> myFsm</Link>
        <span className="header-spacer" />
        {connected ? (
          <Link className="btn btn-small" to="/">Mon espace</Link>
        ) : (
          <div className="actions">
            <Link className="btn btn-secondary btn-small lp-hide-xs" to="/connexion">Connexion</Link>
            <Link className="btn btn-small" to="/inscription">S'inscrire</Link>
          </div>
        )}
      </header>

      <main>
        {/* ---------- Ouverture ---------- */}
        <section className="lp-hero">
          <div className="lp-hero-text">
            {fsm
              ? <span className="lp-pill"><img className="lp-pill-logo" src="/fsm-logo.webp" alt="" width={24} height={24} /> Faculté des Sciences de Monastir</span>
              : <span className="lp-pill"><span className="lp-pill-dot" /> {UNOFFICIAL}</span>}
            <h1>Le réseau des étudiants de la <span className="lp-mark">FSM</span>.</h1>
            <p className="lp-lede">
              Ton emploi du temps toujours à jour, les annonces de ta classe, les cours partagés. Et bientôt les clubs et les événements.
            </p>
            <div className="actions">
              {connected ? (
                <Link className="btn" to="/">Accéder à mon espace <Icon name="arrowRight" size={18} /></Link>
              ) : (
                <>
                  <Link className="btn" to="/inscription">Rejoindre myFsm <Icon name="arrowRight" size={18} /></Link>
                  <Link className="btn btn-secondary" to="/connexion">J'ai déjà un compte</Link>
                </>
              )}
            </div>
            {classCount > 0 && (
              <dl className="lp-stats">
                <div><dt>Classes</dt><dd>{classCount}</dd></div>
                <div><dt>Filières</dt><dd>{programs.length}</dd></div>
                <div><dt>Mise à jour</dt><dd>Chaque nuit</dd></div>
              </dl>
            )}
          </div>

          <div className="lp-hero-visual" aria-hidden>
            <div className="lp-blob" />
            <figure className="lp-phone"><img src={todayShot} alt="" /></figure>
            <span className="lp-sticker lp-sticker-1"><span className="kind-dot kind-cr" /> Prochain cours · 12:00</span>
            <span className="lp-sticker lp-sticker-2"><Icon name="shield" size={16} /> Compte vérifié</span>
            <span className="lp-sticker lp-sticker-3"><Icon name="users" size={16} /> LSI 1 · TD 3 · TP 6</span>
          </div>
        </section>

        {/* ---------- Disponible ---------- */}
        <section className="lp-section">
          <div className="lp-section-head">
            <span className="lp-eyebrow">Déjà disponible</span>
            <h2>Tout ce qu'il faut pour ta journée à la fac</h2>
          </div>
          <div className="lp-bento">
            <article className="lp-card lp-card-hero tone-violet">
              <span className="tile-icon"><Icon name="calendar" /></span>
              <h3>Ton emploi du temps, toujours à jour</h3>
              <p>Le cours en cours, le suivant, toute la semaine. Récupéré sur EduPage chaque nuit, semaines A et B comprises.</p>
              <div className="lp-mini-week">
                <span className="kind-bg-cr"><b>08:30</b> Analyse 1 · A-6</span>
                <span className="kind-bg-td"><b>10:15</b> Algèbre 1 · TD · 101</span>
                <span className="kind-bg-tp"><b>13:45</b> Programmation · TP · INF.301</span>
              </div>
            </article>
            {AVAILABLE.map((f) => (
              <article key={f.title} className={`lp-card tone-${f.tone}`}>
                <span className="tile-icon"><Icon name={f.icon} /></span>
                <h3>{f.title}</h3>
                <p>{f.text}</p>
              </article>
            ))}
          </div>
        </section>

        {/* ---------- Bientôt ---------- */}
        <section className="lp-section">
          <div className="lp-section-head">
            <span className="lp-eyebrow lp-eyebrow-pink">Bientôt</span>
            <h2>Et ce n'est que le début du réseau</h2>
          </div>
          <div className="lp-soon">
            {SOON.map((f) => (
              <article key={f.title} className={`lp-soon-card tone-${f.tone}`}>
                <span className="lp-soon-icon"><Icon name={f.icon} /></span>
                <div>
                  <h3>{f.title} <span className="lp-badge">Bientôt</span></h3>
                  <p>{f.text}</p>
                </div>
              </article>
            ))}
          </div>
        </section>

        {!connected && (
          <section className="lp-cta">
            <h2>Ta place est prête.</h2>
            <p>Inscription gratuite, en moins d'une minute.</p>
            <Link className="btn lp-cta-btn" to="/inscription">Rejoindre myFsm <Icon name="arrowRight" size={18} /></Link>
          </section>
        )}
      </main>

      <footer className="lp-footer">
        <span className="brand"><img src="/icon.svg" alt="" /> myFsm</span>
        <span className="lp-footer-fac">{fsm && <img src="/fsm-logo.webp" alt="" width={28} height={28} />} Fait par et pour les étudiants de la Faculté des Sciences de Monastir.{!fsm && ` ${UNOFFICIAL}.`}</span>
      </footer>
    </div>
  );
}
