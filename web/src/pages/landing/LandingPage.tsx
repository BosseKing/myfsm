import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { groupTreeQuery } from "../../components/GroupPicker";
import adminShot from "../../assets/screens/admin.webp";
import inscriptionShot from "../../assets/screens/inscription.webp";
import profilShot from "../../assets/screens/profil.webp";
import "./landing.css";

/** Icônes au trait, dessinées en SVG (couleur héritée de la carte). */
const ICONS = {
  classe: <path d="M3 9l9-5 9 5-9 5-9-5zm4 2.5V16c0 1.7 2.2 3 5 3s5-1.3 5-3v-4.5" />,
  verifie: <><path d="M12 3l7 3v5c0 4.5-3 8-7 10-4-2-7-5.5-7-10V6l7-3z" /><path d="M9 12l2 2 4-4" /></>,
  sync: <><path d="M20 12a8 8 0 0 1-14 5.3M4 12a8 8 0 0 1 14-5.3" /><path d="M18 3v4h-4M6 21v-4h4" /></>,
  delegue: <><circle cx="9" cy="8" r="3.2" /><path d="M3 20c0-3.3 2.7-6 6-6s6 2.7 6 6" /><path d="M16 4.5a3 3 0 0 1 0 6M18 14.5c1.8.8 3 2.7 3 5" /></>,
  mobile: <><rect x="7" y="2.5" width="10" height="19" rx="2.5" /><path d="M11 18.5h2" /></>,
  securite: <><rect x="5" y="10.5" width="14" height="10" rx="2" /><path d="M8 10.5V7.5a4 4 0 0 1 8 0v3" /></>,
};

const FEATURES: { icon: keyof typeof ICONS; title: string; text: string }[] = [
  { icon: "classe", title: "Ta classe en 4 clics", text: "Filière, niveau, TD, TP, avec les noms complets." },
  { icon: "verifie", title: "Compte vérifié", text: "Un code sur ton adresse universitaire, ou ton délégué." },
  { icon: "sync", title: "Toujours à jour", text: "Classes synchronisées chaque nuit avec EduPage." },
  { icon: "delegue", title: "Espace délégué", text: "La liste de ta classe et la validation des comptes." },
  { icon: "mobile", title: "Sur ton téléphone", text: "S'installe comme une appli, en clair ou en sombre." },
  { icon: "securite", title: "Accès protégés", text: "Mot de passe oublié par code, déconnexion à distance." },
];

function Phone({ src, alt, className = "" }: { src: string; alt: string; className?: string }) {
  return (
    <div className={`lp-phone ${className}`}>
      <img src={src} alt={alt} loading="lazy" decoding="async" />
    </div>
  );
}

/** Page d'accueil publique : l'application montrée en images, peu de texte. */
export function LandingPage() {
  const session = useSession();
  const connected = session.status === "authenticated";
  const tree = useQuery(groupTreeQuery);

  // Chiffres et filières réels, lus dans l'arbre des classes synchronisé avec EduPage.
  const programs = tree.data?.programs ?? [];
  const classCount = programs.reduce(
    (n, p) => n + p.levels.reduce((m, l) => m + l.tds.reduce((k, td) => k + td.tps.length, 0), 0),
    0,
  );

  return (
    <div className="lp">
      <header className="lp-nav">
        <Link to="/accueil" className="brand">
          <img src="/icon.svg" alt="" /> myFsm
        </Link>
        <span className="header-spacer" />
        {connected ? (
          <Link className="btn btn-small" to="/">Mon espace</Link>
        ) : (
          <>
            <Link className="lp-nav-link" to="/connexion">Connexion</Link>
            <Link className="btn btn-small" to="/inscription">S'inscrire</Link>
          </>
        )}
      </header>

      <section className="lp-hero">
        <div className="lp-hero-copy">
          <p className="lp-kicker"><span className="lp-sun" aria-hidden /> Faculté des Sciences de Monastir</p>
          <h1>
            La fac,{" "}
            <em className="lp-underline">
              entre nous.
              <svg viewBox="0 0 240 14" preserveAspectRatio="none" aria-hidden>
                <path d="M3 9.5C42 3 86 13 128 6.5S204 3.5 237 8" />
              </svg>
            </em>
          </h1>
          <p className="lp-lede">Ta classe, ton délégué, ton compte vérifié. Une seule appli.</p>
          <div className="lp-actions">
            {connected ? (
              <Link className="btn lp-btn" to="/">Accéder à mon espace →</Link>
            ) : (
              <>
                <Link className="btn lp-btn" to="/inscription">Créer mon compte →</Link>
                <Link className="lp-link" to="/connexion">J'ai déjà un compte</Link>
              </>
            )}
          </div>
          {classCount > 0 && (
            <p className="lp-proof">
              <strong>{classCount}</strong> classes · <strong>{programs.length}</strong> filières
            </p>
          )}
        </div>

        <div className="lp-hero-shots">
          <span className="lp-blob" aria-hidden />
          <Phone src={inscriptionShot} alt="Choix de la classe à l'inscription" className="lp-phone-back" />
          <Phone src={profilShot} alt="Profil d'un étudiant vérifié" className="lp-phone-front" />
        </div>
      </section>

      {programs.length > 0 && (
        <div className="lp-marquee" aria-label="Filières disponibles">
          <div className="lp-marquee-track">
            {[0, 1].map((copy) => (
              <ul key={copy} aria-hidden={copy === 1}>
                {programs.map((p) => (
                  <li key={p.program}><b>{p.program}</b> {p.name !== p.program ? p.name : ""}</li>
                ))}
              </ul>
            ))}
          </div>
        </div>
      )}

      <section className="lp-section">
        <h2 className="lp-title">Ce que tu y trouves</h2>
        <ul className="lp-features">
          {FEATURES.map((f) => (
            <li key={f.title} className="lp-feature">
              <svg viewBox="0 0 24 24" aria-hidden>{ICONS[f.icon]}</svg>
              <h3>{f.title}</h3>
              <p>{f.text}</p>
            </li>
          ))}
        </ul>
      </section>

      <section className="lp-section">
        <h2 className="lp-title">Côté administration</h2>
        <div className="lp-browser">
          <div className="lp-browser-bar" aria-hidden><i /><i /><i /><span>myfsm · Synchro</span></div>
          <img src={adminShot} alt="Synchronisation des classes avec EduPage" loading="lazy" decoding="async" />
        </div>
      </section>

      {!connected && (
        <section className="lp-ticket">
          <h2>Ta place est prête.</h2>
          <Link className="btn lp-btn" to="/inscription">Créer mon compte →</Link>
        </section>
      )}

      <footer className="lp-footer">
        <span>myFsm</span>
        <span>Fait à Monastir, pour les étudiants de la FSM.</span>
      </footer>
    </div>
  );
}
