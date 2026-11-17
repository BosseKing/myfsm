/**
 * Illustrations de la page d'accueil, en SVG en ligne : elles suivent les couleurs du thème
 * (clair / sombre) et ne pèsent presque rien sur mobile.
 */

/** Téléphone affichant le profil et la journée de cours. */
export function HeroIllustration() {
  return (
    <svg viewBox="0 0 420 380" role="img" aria-label="L'application FSM Hub sur un téléphone" className="illus">
      <defs>
        <linearGradient id="hero-bg" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="var(--primary)" stopOpacity=".22" />
          <stop offset="1" stopColor="var(--primary)" stopOpacity=".04" />
        </linearGradient>
      </defs>
      <circle cx="220" cy="190" r="170" fill="url(#hero-bg)" />
      <circle cx="70" cy="70" r="14" fill="var(--warning)" opacity=".7" />
      <circle cx="372" cy="300" r="9" fill="var(--success)" opacity=".7" />
      <rect x="352" y="70" width="18" height="18" rx="4" fill="var(--primary)" opacity=".5" transform="rotate(18 361 79)" />

      {/* Téléphone */}
      <rect x="140" y="28" width="168" height="330" rx="26" fill="var(--text)" opacity=".9" />
      <rect x="150" y="40" width="148" height="306" rx="18" fill="var(--surface)" />
      <rect x="200" y="47" width="48" height="6" rx="3" fill="var(--border)" />

      {/* En-tête de l'app */}
      <rect x="150" y="62" width="148" height="34" fill="var(--primary)" />
      <circle cx="168" cy="79" r="8" fill="var(--on-primary)" opacity=".9" />
      <rect x="182" y="75" width="52" height="8" rx="4" fill="var(--on-primary)" opacity=".9" />

      {/* Carte profil */}
      <rect x="160" y="106" width="128" height="58" rx="10" fill="var(--bg)" stroke="var(--border)" />
      <circle cx="182" cy="128" r="12" fill="var(--primary-soft)" />
      <circle cx="182" cy="124" r="5" fill="var(--primary)" />
      <path d="M173 136a9 7 0 0 1 18 0" fill="var(--primary)" />
      <rect x="200" y="118" width="70" height="7" rx="3.5" fill="var(--text)" opacity=".75" />
      <rect x="200" y="131" width="48" height="6" rx="3" fill="var(--muted)" opacity=".6" />
      <rect x="170" y="148" width="58" height="10" rx="5" fill="var(--success-soft)" />
      <circle cx="177" cy="153" r="3" fill="var(--success)" />
      <rect x="183" y="151" width="38" height="4" rx="2" fill="var(--success)" />

      {/* Journée de cours */}
      {[0, 1, 2].map((i) => (
        <g key={i} transform={`translate(160 ${176 + i * 48})`}>
          <rect width="128" height="40" rx="9" fill="var(--bg)" stroke="var(--border)" />
          <rect x="0" y="0" width="5" height="40" rx="2.5"
            fill={["var(--primary)", "var(--warning)", "var(--success)"][i]} />
          <rect x="14" y="10" width={[62, 74, 54][i]} height="6" rx="3" fill="var(--text)" opacity=".7" />
          <rect x="14" y="23" width="38" height="5" rx="2.5" fill="var(--muted)" opacity=".55" />
          <rect x="92" y="21" width="26" height="9" rx="4.5" fill="var(--primary-soft)" />
        </g>
      ))}

      {/* Barre de navigation */}
      <rect x="150" y="320" width="148" height="26" fill="var(--bg)" />
      {[0, 1, 2, 3].map((i) => (
        <circle key={i} cx={172 + i * 35} cy="333" r="5" fill={i === 0 ? "var(--primary)" : "var(--border)"} />
      ))}

      {/* Bulle « vérifié » */}
      <g transform="translate(296 128)">
        <rect width="104" height="44" rx="12" fill="var(--surface)" stroke="var(--border)" />
        <circle cx="22" cy="22" r="11" fill="var(--success)" />
        <path d="M16.5 22.5l4 4 7.5-8" stroke="var(--surface)" strokeWidth="3" fill="none" strokeLinecap="round" strokeLinejoin="round" />
        <rect x="40" y="15" width="52" height="6" rx="3" fill="var(--text)" opacity=".7" />
        <rect x="40" y="26" width="36" height="5" rx="2.5" fill="var(--muted)" opacity=".55" />
      </g>

      {/* Bulle « classe » */}
      <g transform="translate(36 214)">
        <rect width="118" height="50" rx="12" fill="var(--surface)" stroke="var(--border)" />
        <rect x="12" y="12" width="26" height="26" rx="7" fill="var(--primary-soft)" />
        <path d="M18 29l7-12 7 12z" fill="var(--primary)" />
        <rect x="46" y="16" width="58" height="6" rx="3" fill="var(--text)" opacity=".7" />
        <rect x="46" y="28" width="42" height="5" rx="2.5" fill="var(--muted)" opacity=".55" />
      </g>
    </svg>
  );
}

/** Choix de classe en cascade : filière → niveau → TD → TP. */
export function CascadeIllustration() {
  const rows = ["Filière", "Niveau", "TD", "TP"];
  return (
    <svg viewBox="0 0 220 150" role="img" aria-label="Choix de la classe en quatre étapes" className="illus">
      {rows.map((label, i) => (
        <g key={label} transform={`translate(${20 + i * 14} ${14 + i * 32})`}>
          <rect width="150" height="24" rx="7" fill="var(--surface)" stroke={i === 3 ? "var(--primary)" : "var(--border)"} strokeWidth={i === 3 ? 2 : 1} />
          <text x="10" y="16" fontSize="11" fill="var(--muted)" fontFamily="inherit">{label}</text>
          <rect x="58" y="9" width={[70, 40, 30, 30][i]} height="6" rx="3" fill="var(--text)" opacity=".65" />
          <path d="M136 10l4 4 4-4" stroke="var(--muted)" strokeWidth="1.6" fill="none" strokeLinecap="round" />
        </g>
      ))}
      <circle cx="198" cy="122" r="12" fill="var(--success)" />
      <path d="M192.5 122.5l4 4 7-8" stroke="var(--surface)" strokeWidth="2.6" fill="none" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

/** Code à 6 chiffres reçu sur l'adresse universitaire. */
export function VerifyIllustration() {
  return (
    <svg viewBox="0 0 220 150" role="img" aria-label="Code de vérification reçu par e-mail" className="illus">
      <rect x="30" y="20" width="120" height="80" rx="10" fill="var(--surface)" stroke="var(--border)" />
      <path d="M30 30l60 40 60-40" stroke="var(--primary)" strokeWidth="2.4" fill="none" strokeLinejoin="round" />
      <g transform="translate(64 96)">
        <rect width="140" height="40" rx="10" fill="var(--primary)" />
        {[0, 1, 2, 3, 4, 5].map((i) => (
          <text key={i} x={14 + i * 21} y="27" fontSize="18" fontWeight="700" fill="var(--on-primary)" fontFamily="ui-monospace, monospace">
            {"482913"[i]}
          </text>
        ))}
      </g>
    </svg>
  );
}

/** Synchronisation nocturne avec l'emploi du temps EduPage. */
export function SyncIllustration() {
  return (
    <svg viewBox="0 0 220 150" role="img" aria-label="Classes synchronisées avec l'emploi du temps" className="illus">
      <rect x="18" y="26" width="84" height="98" rx="10" fill="var(--surface)" stroke="var(--border)" />
      {[0, 1, 2, 3].map((r) =>
        [0, 1, 2].map((c) => (
          <rect key={`${r}-${c}`} x={28 + c * 23} y={40 + r * 20} width="18" height="14" rx="3"
            fill={(r + c) % 3 === 0 ? "var(--primary)" : "var(--primary-soft)"} opacity={(r + c) % 3 === 0 ? 0.85 : 1} />
        )),
      )}
      <path d="M118 62a34 34 0 0 1 56-8" stroke="var(--primary)" strokeWidth="3" fill="none" strokeLinecap="round" />
      <path d="M170 44l5 11-12 1" stroke="var(--primary)" strokeWidth="3" fill="none" strokeLinecap="round" strokeLinejoin="round" />
      <path d="M182 92a34 34 0 0 1-56 8" stroke="var(--success)" strokeWidth="3" fill="none" strokeLinecap="round" />
      <path d="M130 110l-5-11 12-1" stroke="var(--success)" strokeWidth="3" fill="none" strokeLinecap="round" strokeLinejoin="round" />
      <circle cx="196" cy="30" r="12" fill="var(--warning-soft)" />
      <path d="M200 24a8 8 0 1 0 0 12 6.5 6.5 0 0 1 0-12z" fill="var(--warning)" />
    </svg>
  );
}
