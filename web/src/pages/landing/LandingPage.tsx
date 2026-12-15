import type { ReactNode } from "react";
import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { Icon, type IconName } from "../../components/Icon";
import { useFsmBranding } from "../../components/branding";
import todayShot from "../../assets/screens/today-mobile.webp";
import { AppSection } from "./AppSection";
import "./landing.css";

type Feature = { icon: IconName; tone: "violet" | "mint" | "sky" | "pink"; title: string; text: ReactNode };

/** Ce que fait la plateforme aujourd'hui : rien d'annoncé, rien d'inventé. */
const FEATURES: Feature[] = [
  { icon: "calendar", tone: "violet", title: "Votre emploi du temps", text: "Le cours en cours, le suivant et toute la semaine, récupérés sur EduPage chaque nuit." },
  { icon: "feed", tone: "pink", title: "Les annonces de votre classe", text: "Enseignants, administration et délégué : tout arrive au même endroit." },
  { icon: "book", tone: "mint", title: "Cours et TD partagés", text: "Résumés, TD et examens corrigés, classés par matière et par niveau." },
  { icon: "shield", tone: "sky", title: "Entre étudiants de la FSM", text: <>Chaque compte est vérifié par un code envoyé sur l'adresse universitaire <span className="lp-nowrap">@fsm.u-monastir.tn</span>.</> },
];

/** Page d'accueil publique : myFsm, le réseau des étudiants de la FSM. */
export function LandingPage() {
  const session = useSession();
  const connected = session.status === "authenticated";
  const fsm = useFsmBranding();

  return (
    <div className="lp">
      <header className="lp-nav">
        <div className="lp-nav-inner">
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
        </div>
      </header>

      <main>
        <section className="lp-hero">
          <div className="lp-hero-text">
            {fsm && (
              <span className="lp-faculty"><img src="/fsm-logo.webp" alt="" width={24} height={24} /> Faculté des Sciences de Monastir</span>
            )}
            <h1>Le réseau des étudiants de la <span className="lp-accent">FSM</span>.</h1>
            <p className="lp-lede">
              Votre emploi du temps toujours à jour, les annonces de votre classe et les cours partagés, sur un réseau réservé aux étudiants de la fac.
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
          </div>

          <div className="lp-hero-visual">
            <div className="lp-blob" aria-hidden />
            <figure className="lp-phone">
              <img src={todayShot} width={780} height={1688} alt="L'accueil de myFsm sur téléphone : le cours en cours, la journée et le réseau." />
            </figure>
          </div>
        </section>

        <section className="lp-features" aria-label="Fonctionnalités">
          {FEATURES.map((f) => (
            <article key={f.title} className={`lp-feature lp-tone-${f.tone}`}>
              <span className="lp-feature-icon"><Icon name={f.icon} size={20} /></span>
              <h2>{f.title}</h2>
              <p>{f.text}</p>
            </article>
          ))}
        </section>

        <AppSection />
      </main>

      <footer className="lp-footer">
        <div className="lp-footer-inner">
          <span className="brand"><img src="/icon.svg" alt="" /> myFsm</span>
          {fsm && <img className="lp-footer-fac" src="/fsm-logo.webp" alt="Faculté des Sciences de Monastir" width={28} height={28} />}
        </div>
      </footer>
    </div>
  );
}
