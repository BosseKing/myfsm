import { useState, useSyncExternalStore } from "react";
import { useAppConfig } from "../../components/branding";
import { Icon } from "../../components/Icon";
import { installPrompt, isIos, isStandalone } from "../../pwa";
import appShot from "../../assets/screens/app-timetable.webp";

/**
 * « L'application myFsm » : boutons Google Play / App Store dès que les liens sont configurés (appli publiée).
 * D'ici là, installation du site comme une appli (PWA) : bouton du navigateur, ou mode d'emploi sur iPhone.
 */
export function AppSection() {
  const config = useAppConfig().data;
  const android = config?.androidAppUrl ?? null;
  const ios = config?.iosAppUrl ?? null;
  const stores = android || ios;

  return (
    <section className="lp-app" aria-labelledby="lp-app-title">
      <div className="lp-app-text">
        <h2 id="lp-app-title">L'application myFsm</h2>
        <p className="lp-lede">
          Votre emploi du temps dans la poche, lisible même sans connexion, et le fil de votre classe à portée de main.
        </p>
        {stores ? (
          <div className="actions">
            {android && (
              <a className="btn lp-store" href={android} target="_blank" rel="noopener noreferrer">
                <Icon name="arrowDown" size={20} /> <span><small>Disponible sur</small>Google Play</span>
              </a>
            )}
            {ios && (
              <a className="btn lp-store" href={ios} target="_blank" rel="noopener noreferrer">
                <Icon name="arrowDown" size={20} /> <span><small>Télécharger dans</small>l'App Store</span>
              </a>
            )}
          </div>
        ) : <InstallWebApp />}
      </div>
      <figure className="lp-phone lp-app-phone">
        <img src={appShot} width={780} height={1688} alt="L'emploi du temps dans l'application myFsm : la journée, cours par cours." />
      </figure>
    </section>
  );
}

/** Installer le site comme une appli : bouton du navigateur (Android, ordinateur) ou mode d'emploi (iPhone). */
function InstallWebApp() {
  const available = useSyncExternalStore(installPrompt.subscribe, installPrompt.available, () => false);
  const [done, setDone] = useState(false);

  if (done || isStandalone()) {
    return <p className="lp-app-note"><Icon name="check" size={18} /> myFsm est installée sur cet appareil.</p>;
  }
  if (available) {
    return (
      <div className="actions">
        <button type="button" className="btn" onClick={() => void installPrompt.open().then(setDone)}>
          <Icon name="arrowDown" size={18} /> Installer l'application
        </button>
      </div>
    );
  }
  if (isIos()) {
    return (
      <p className="lp-app-note">
        Sur iPhone, dans Safari : touchez <strong>Partager</strong> puis <strong>« Sur l'écran d'accueil »</strong>.
      </p>
    );
  }
  return (
    <p className="lp-app-note">
      Ouvrez myFsm sur votre téléphone : votre navigateur proposera de l'ajouter à l'écran d'accueil, comme une appli.
    </p>
  );
}
