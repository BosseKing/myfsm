import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { useSession } from "../../auth/session";
import { groupTreeQuery } from "../../components/GroupPicker";
import "./landing.css";

/** Page d'accueil publique : présente FSM Hub aux étudiants et mène à l'inscription. */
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

      {/* ---------- Ouverture ---------- */}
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
          <p className="lp-lede">
            Ta classe, tes camarades et ton délégué au même endroit, avec les vraies classes de l'emploi du
            temps, remises à jour chaque nuit.
          </p>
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
              <strong>{classCount}</strong> classes et <strong>{programs.length}</strong> filières déjà en ligne
            </p>
          )}
        </div>

        <div className="lp-collage" aria-hidden>
          <div className="lp-card-id">
            <div className="lp-card-id-band">
              <span>FSM · Monastir</span>
              <span>2026 – 2027</span>
            </div>
            <div className="lp-card-id-body">
              <div className="lp-avatar">YB</div>
              <div>
                <b>Yasmine Ben Salah</b>
                <span>Licence Sciences de l'Informatique</span>
                <span className="lp-chip">LSI 2 · TD 3 · TP 5</span>
              </div>
            </div>
            <div className="lp-barcode" />
            <span className="lp-stamp">Vérifiée</span>
          </div>

          <div className="lp-note">
            <span className="lp-note-dot" />
            <div>
              <b>Ton délégué a validé ton compte</b>
              <span>Mohamed A. · il y a 2 min</span>
            </div>
          </div>

          <div className="lp-code">
            <span>Ton code</span>
            <div>{"482913".split("").map((d, i) => <i key={i}>{d}</i>)}</div>
          </div>

          <svg className="lp-waves" viewBox="0 0 400 60" preserveAspectRatio="none">
            <path d="M0 20c33-14 67-14 100 0s67 14 100 0 67-14 100 0 67 14 100 0" />
            <path d="M0 42c33-14 67-14 100 0s67 14 100 0 67-14 100 0 67 14 100 0" />
          </svg>
        </div>
      </section>

      {/* ---------- Les vraies filières, qui défilent ---------- */}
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

      {/* ---------- Ce que ça change ---------- */}
      <section className="lp-section">
        <div className="lp-section-head">
          <span className="lp-eyebrow">Au quotidien</span>
          <h2>Pensé pour ta vie d'étudiant, pas pour un formulaire.</h2>
        </div>

        <div className="lp-bento">
          <article className="lp-tile lp-tile-wide">
            <h3>Ta classe, sans te tromper</h3>
            <p>Filière, niveau, TD, TP : quatre choix guidés, avec les noms complets. Fini les « LGLSI2ATD2TP4 » à recopier.</p>
            <div className="lp-cascade" aria-hidden>
              <span>Licence Sciences de l'Informatique</span>
              <span>2<sup>e</sup> année</span>
              <span>TD 3</span>
              <span className="on">TP 5 ✓</span>
            </div>
          </article>

          <article className="lp-tile">
            <h3>Vérifié en deux minutes</h3>
            <p>Un code à 6 chiffres sur ton adresse <span className="nowrap">@fsm.u-monastir.tn</span>. Pas de messagerie ? Ton délégué s'en charge.</p>
          </article>

          <article className="lp-tile lp-tile-ink">
            <span className="lp-big">03:30</span>
            <h3>Pendant que tu dors</h3>
            <p>Chaque nuit, les classes sont comparées à EduPage. Si la tienne change de nom, tu suis automatiquement.</p>
          </article>

          <article className="lp-tile lp-tile-wide">
            <div className="lp-faces" aria-hidden>
              <i>AK</i><i>SM</i><i>RB</i><i>+24</i>
            </div>
            <h3>Ton délégué, ton relais</h3>
            <p>Il voit la liste de sa classe et valide les camarades qui n'ont pas encore accès à leur messagerie.</p>
          </article>

          <article className="lp-tile lp-tile-sea lp-tile-wide">
            <h3>Dans ta poche, comme une vraie appli</h3>
            <p>Ajoute FSM Hub à ton écran d'accueil : ça s'ouvre en plein écran, ça charge vite, même en 3G dans le bus.
              Et le mode sombre suit celui de ton téléphone.</p>
          </article>

          <article className="lp-tile">
            <h3>Tes accès, protégés</h3>
            <p>Mot de passe oublié par code, déconnexion de tous tes appareils en un geste.</p>
          </article>
        </div>
      </section>

      {/* ---------- Comment ça marche ---------- */}
      <section className="lp-section">
        <div className="lp-section-head">
          <span className="lp-eyebrow">Trois minutes, montre en main</span>
          <h2>Comment ça marche</h2>
        </div>
        <ol className="lp-steps">
          <li>
            <span className="lp-num">01</span>
            <h3>Tu t'inscris</h3>
            <p>Ton nom, ton e-mail perso, un mot de passe et ta classe. C'est tout.</p>
          </li>
          <li>
            <span className="lp-num">02</span>
            <h3>Tu confirmes</h3>
            <p>Le code arrive sur ta boîte universitaire ; tu le recopies, ton compte est vérifié.</p>
          </li>
          <li>
            <span className="lp-num">03</span>
            <h3>Tu n'y penses plus</h3>
            <p>Changement de TP, nouvelle année : l'application te prévient au bon moment.</p>
          </li>
        </ol>
      </section>

      {/* ---------- Pour qui ---------- */}
      <section className="lp-section">
        <div className="lp-section-head">
          <span className="lp-eyebrow">Pour qui ?</span>
          <h2>Chacun son espace</h2>
        </div>
        <dl className="lp-roles">
          <div><dt>Étudiant·e</dt><dd>Ton profil, ta classe, la vérification de ton compte et le changement de classe en cours d'année.</dd></div>
          <div><dt>Délégué·e</dt><dd>La liste de ta classe et la validation des comptes de tes camarades.</dd></div>
          <div><dt>Administration</dt><dd>Les comptes, les invitations des enseignants et la synchronisation des classes.</dd></div>
        </dl>
        <p className="lp-soon"><span className="lp-sun" aria-hidden /> Bientôt : ton emploi du temps personnel et les salles libres en temps réel.</p>
      </section>

      {!connected && (
        <section className="lp-ticket">
          <div>
            <h2>Ta place est déjà prête.</h2>
            <p>L'inscription prend moins d'une minute, et c'est gratuit.</p>
          </div>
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
