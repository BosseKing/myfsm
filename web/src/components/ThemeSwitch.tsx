import { setTheme, THEMES, useTheme, type ThemeChoice } from "../theme";
import { Icon, type IconName } from "./Icon";

const ICONS: Record<ThemeChoice, IconName> = { light: "sun", dark: "moon", system: "monitor" };

/** Choix de l'apparence : Clair / Sombre / Système (mémorisé sur cet appareil). */
export function ThemeSwitch({ compact }: { compact?: boolean }) {
  const theme = useTheme();
  return (
    <div className={`segmented${compact ? " segmented-compact" : ""}`} role="radiogroup" aria-label="Apparence">
      {THEMES.map(([key, label]) => (
        <button key={key} type="button" role="radio" aria-checked={theme === key} onClick={() => setTheme(key)}>
          <Icon name={ICONS[key]} size={16} /> <span>{label}</span>
        </button>
      ))}
    </div>
  );
}
