import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { CascadeIllustration, HeroIllustration, SyncIllustration, VerifyIllustration } from "./Illustrations";

const FEATURES = [
  { icon: "🎓", title: "Ta classe en quelques clics", text: "Filière, niveau, TD puis TP : tu choisis ta classe parmi celles de l'emploi du temps officiel, avec les noms complets des filières." },
  { icon: "✅", title: "Compte vérifié", text: "Un code à 6 chiffres sur ton adresse universitaire, ou la validation par ton délégué de classe." },
  { icon: "🔄", title: "Toujours à jour", text: "Les classes sont synchronisées chaque nuit avec EduPage. Si ta classe est renommée, tu y es rattaché automatiquement." },
  { icon: "🧑‍🏫", title: "Espace délégué", text: "Le délégué voit les étudiants de sa classe et valide ceux qui n'ont pas accès à leur messagerie universitaire." },
  { icon: "🔒", title: "Sécurisé", text: "Mot de passe oublié par code e-mail, déconnexion de tous les appareils, comptes suspendus par l'administration." },
  { icon: "📱", title: "Sur ton téléphone", text: "Installe FSM Hub sur ton écran d'accueil comme une vraie application : rapide, légère, en mode clair ou sombre." },
];

const STEPS = [
  { title: "Crée ton compte", text: "Nom, e-mail personnel, mot de passe et ta classe.", Illus: CascadeIllustration },
  { title: "Vérifie-le", text: "Reçois un code sur ton adresse universitaire.", Illus: VerifyIllustration },
  { title: "C'est prêt", text: "Ta classe reste à jour toute l'année, automatiquement.", Illus: SyncIllustration },
];

/** Page d'accueil publique : présente FSM Hub et mène à l'inscription. */
export function LandingPage() {
  const session = useSession();
  const connected = session.status === "authenticated";

  return (
    <div className="landing">
      <header className="landing-header">
        <Link to="/accueil" className="brand">
          <img src="/icon.svg" alt="" /> FSM Hub
        </Link>
        <span className="header-spacer" />
        {connected ? (
          <Link className="btn btn-small" to="/">Mon espace</Link>
        ) : (
          <>
            <Link className="btn btn-secondary btn-small" to="/connexion">Connexion</Link>
            <Link className="btn btn-small hide-mobile" to="/inscription">Inscription</Link>
          </>
        )}
      </header>

      <section className="hero">
        <div className="hero-text">
          <span className="eyebrow">Faculté des Sciences de Monastir</span>
          <h1>Toute ta vie à la fac, dans une seule application.</h1>
          <p>
            FSM Hub rassemble les étudiants, les délégués et les enseignants de la FSM autour de leurs classes,
            synchronisées avec l'emploi du temps officiel.
          </p>
          <div className="hero-actions">
            {connected ? (
              <Link className="btn btn-large" to="/">Accéder à mon espace</Link>
            ) : (
              <>
                <Link className="btn btn-large" to="/inscription">Créer mon compte</Link>
                <Link className="btn btn-secondary btn-large" to="/connexion">J'ai déjà un compte</Link>
              </>
            )}
          </div>
          <p className="small muted">Gratuit · réservé aux étudiants et au personnel de la FSM</p>
        </div>
        <div className="hero-illus">
          <HeroIllustration />
        </div>
      </section>

      <section className="landing-section">
        <h2>Ce que tu peux faire</h2>
        <div className="feature-grid">
          {FEATURES.map((f) => (
            <article key={f.title} className="feature">
              <span className="feature-icon" aria-hidden>{f.icon}</span>
              <h3>{f.title}</h3>
              <p>{f.text}</p>
            </article>
          ))}
        </div>
      </section>

      <section className="landing-section">
        <h2>Comment ça marche</h2>
        <ol className="steps">
          {STEPS.map(({ title, text, Illus }, i) => (
            <li key={title} className="step">
              <div className="step-illus"><Illus /></div>
              <span className="step-num">{i + 1}</span>
              <h3>{title}</h3>
              <p>{text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section className="landing-section roles">
        <h2>Pour chacun son espace</h2>
        <div className="feature-grid">
          <article className="feature"><h3>Étudiants</h3><p>Profil, classe, vérification du compte et changement de classe en cours d'année.</p></article>
          <article className="feature"><h3>Délégués</h3><p>La liste de leur classe et la validation des comptes de leurs camarades.</p></article>
          <article className="feature"><h3>Administration</h3><p>Gestion des comptes, invitations des enseignants et synchronisation des classes.</p></article>
        </div>
        <p className="muted small soon">Prochainement : emploi du temps personnel et salles libres en temps réel.</p>
      </section>

      {!connected && (
        <section className="cta">
          <h2>Prêt à commencer ?</h2>
          <p>L'inscription prend moins d'une minute.</p>
          <Link className="btn btn-large btn-inverse" to="/inscription">Créer mon compte</Link>
        </section>
      )}

      <footer className="landing-footer">
        <span>© {new Date().getFullYear()} FSM Hub · Faculté des Sciences de Monastir</span>
      </footer>
    </div>
  );
}
