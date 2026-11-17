import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { groupTreeQuery } from "../../components/GroupPicker";
import adminShot from "../../assets/screens/admin.webp";
import delegueShot from "../../assets/screens/delegue.webp";
import inscriptionShot from "../../assets/screens/inscription.webp";
import profilShot from "../../assets/screens/profil.webp";
import verificationShot from "../../assets/screens/verification.webp";
import "./landing.css";

/** Captures réelles de l'application (données fictives). */
const GALLERY = [
  { src: inscriptionShot, caption: "Choisis ta classe" },
  { src: verificationShot, caption: "Vérifie ton compte" },
  { src: profilShot, caption: "Retrouve ton profil" },
  { src: delegueShot, caption: "Valide ta classe", tag: "Délégués" },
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
          <img src="/icon.svg" alt="" /> FSM Hub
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
        <h2 className="lp-title">En images</h2>
        <ul className="lp-gallery">
          {GALLERY.map((g) => (
            <li key={g.caption}>
              <Phone src={g.src} alt={g.caption} />
              <p>{g.tag && <span className="lp-tag">{g.tag}</span>}{g.caption}</p>
            </li>
          ))}
        </ul>
      </section>

      <section className="lp-section">
        <h2 className="lp-title">Côté administration</h2>
        <div className="lp-browser">
          <div className="lp-browser-bar" aria-hidden><i /><i /><i /><span>fsmhub · Synchro</span></div>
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
        <span>FSM Hub</span>
        <span>Fait à Monastir, pour les étudiants de la FSM.</span>
      </footer>
    </div>
  );
}
