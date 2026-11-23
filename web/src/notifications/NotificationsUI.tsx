import "./notifications.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link, useLocation, useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { formatRelative } from "../announcements/announcements";
import { EmptyState, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Menu } from "../components/Menu";
import { Modal } from "../components/Modal";
import { IconAvatar, PersonAvatar } from "../components/Social";
import { Button, ErrorAlert, Loading } from "../components/ui";
import {
  CATEGORY_LABELS, disablePush, enablePush, isIos, isStandalone, kindIcon, MODE_LABELS, pushSupported, useMutes,
  useNotificationActions, useNotificationCount, useNotificationList, usePushStatus,
  type DeliveryMode, type NotificationCategory, type NotificationItem,
} from "./notifications";

// ---------- Une notification ----------

function NotificationRow({ n, onOpen, onRemove }: { n: NotificationItem; onOpen: (n: NotificationItem) => void; onRemove: (n: NotificationItem) => void }) {
  return (
    <li className={`nf-row${n.read ? "" : " is-unread"}${n.unavailable ? " is-unavailable" : ""}`}>
      <button type="button" className="nf-main" onClick={() => onOpen(n)}>
        <span className="nf-visual">
          {n.actor && !n.unavailable ? <PersonAvatar name={n.actor.name} url={n.actor.avatarUrl} size={44} /> : <IconAvatar icon={n.unavailable ? "alert" : kindIcon(n.kind)} size={44} />}
        </span>
        <span className="nf-body">
          <span className="nf-text">{n.text}</span>
          <time className="nf-time" dateTime={n.updatedAt}>{formatRelative(n.updatedAt)}</time>
        </span>
        {!n.read && <span className="nf-dot" aria-label="Non lue" />}
      </button>
      <Menu label="Options de la notification" items={[{ label: "Retirer cette notification", icon: "trash", onSelect: () => onRemove(n) }]} />
    </li>
  );
}

// ---------- Liste (panneau et page) ----------

function NotificationList({ onNavigate, compact }: { onNavigate?: () => void; compact?: boolean }) {
  const [unreadOnly, setUnreadOnly] = useState(false);
  const list = useNotificationList(unreadOnly);
  const { open, readAll, remove } = useNotificationActions();
  const navigate = useNavigate();
  const items = list.data?.pages.flatMap((p) => p.items) ?? [];
  const hasUnread = items.some((n) => !n.read);

  const onOpen = (n: NotificationItem) => {
    open.mutate(n.id, {
      onSuccess: (r) => {
        if (r.unavailable || !r.url) { toast("Ce contenu n'est plus disponible.", "info"); return; }
        onNavigate?.();
        navigate(r.url);
      },
    });
  };

  return (
    <div className={`nf-list${compact ? " is-compact" : ""}`}>
      <div className="nf-toolbar">
        <div className="segmented" role="radiogroup" aria-label="Filtrer">
          <button type="button" role="radio" aria-checked={!unreadOnly} onClick={() => setUnreadOnly(false)}>Toutes</button>
          <button type="button" role="radio" aria-checked={unreadOnly} onClick={() => setUnreadOnly(true)}>Non lues</button>
        </div>
        <button type="button" className="btn-link small" disabled={!hasUnread || readAll.isPending} onClick={() => readAll.mutate()}>
          <Icon name="check" size={16} /> Tout marquer comme lu
        </button>
      </div>
      <PushBanner />
      {list.isPending ? <SkeletonRows count={compact ? 4 : 6} label="Chargement des notifications" />
        : list.isError ? <ErrorAlert error={list.error} />
          : items.length === 0
            ? <EmptyState icon="bell" title={unreadOnly ? "Tout est lu" : "Aucune notification"}>
              {unreadOnly ? "Tu es à jour." : "Les demandes, réponses, annonces et rappels qui te concernent apparaîtront ici."}
            </EmptyState>
            : (
              <ul className="nf-items">
                {items.map((n) => <NotificationRow key={n.id} n={n} onOpen={onOpen} onRemove={(x) => remove.mutate(x.id)} />)}
              </ul>
            )}
      {list.hasNextPage && (
        <div className="nf-more"><Button variant="secondary" size="small" loading={list.isFetchingNextPage} onClick={() => void list.fetchNextPage()}>Voir plus</Button></div>
      )}
      <ErrorAlert error={open.error ?? readAll.error ?? remove.error} />
    </div>
  );
}

// ---------- Cloche de l'en-tête ----------

/** Ordinateur : panneau sous la cloche. Mobile : page /notifications. */
export function NotificationBell() {
  const count = useNotificationCount(true).data?.count ?? 0;
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const location = useLocation();
  const navigate = useNavigate();
  useEffect(() => setOpen(false), [location.pathname]);
  useEffect(() => {
    if (!open) return;
    const close = (e: Event) => { if (root.current && !root.current.contains(e.target as Node)) setOpen(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === "Escape") setOpen(false); };
    document.addEventListener("pointerdown", close);
    document.addEventListener("keydown", esc);
    return () => { document.removeEventListener("pointerdown", close); document.removeEventListener("keydown", esc); };
  }, [open]);

  const onClick = () => {
    if (window.matchMedia("(max-width: 719px)").matches) navigate("/notifications");
    else setOpen(!open);
  };
  const active = open || location.pathname.startsWith("/notifications");
  return (
    <div className="nb" ref={root}>
      <button type="button" className={`nb-trigger${active ? " active" : ""}`} aria-expanded={open} aria-haspopup="dialog"
        aria-label={count > 0 ? `Notifications, ${count} non lues` : "Notifications"} onClick={onClick}>
        <span className="nav-icon">
          <Icon name="bell" size={22} />
          {count > 0 && <span className="nav-count nb-count" aria-hidden>{count > 99 ? "99+" : count}</span>}
        </span>
        <span className="nb-label">Notifications</span>
      </button>
      {open && (
        <div className="nb-panel" role="dialog" aria-label="Notifications">
          <div className="nb-head">
            <h2>Notifications</h2>
            <Link to="/parametres#notifications" className="icon-btn" aria-label="Réglages des notifications" onClick={() => setOpen(false)}><Icon name="settings" size={18} /></Link>
          </div>
          <NotificationList compact onNavigate={() => setOpen(false)} />
        </div>
      )}
    </div>
  );
}

/** Lien de l'espace d'administration, avec le compteur. */
export function AdminNotificationsLink() {
  const count = useNotificationCount(true).data?.count ?? 0;
  return (
    <>
      <Icon name="bell" size={18} /> Notifications
      {count > 0 && <span className="nb-admin-count">{count > 99 ? "99+" : count}</span>}
    </>
  );
}

export function NotificationsPage() {
  return (
    <main className="page page-notifications">
      <header className="nf-page-head">
        <h1>Notifications</h1>
        <Link to="/parametres#notifications" className="btn btn-secondary btn-small"><Icon name="settings" size={16} /> Réglages</Link>
      </header>
      <section className="card nf-card"><NotificationList /></section>
    </main>
  );
}

/** Lien d'une notification push : marque comme lue puis ouvre le contenu (ou « Contenu indisponible »). */
export function OpenNotificationPage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const { open } = useNotificationActions();
  const [unavailable, setUnavailable] = useState(false);
  const started = useRef(false);
  useEffect(() => {
    if (started.current) return;
    started.current = true;
    open.mutate(id, {
      onSuccess: (r) => { if (r.url && !r.unavailable) navigate(r.url, { replace: true }); else setUnavailable(true); },
      onError: () => setUnavailable(true),
    });
  }, [id, open, navigate]);
  if (!unavailable) return <main className="page"><Loading label="Ouverture…" /></main>;
  return (
    <main className="page">
      <EmptyState icon="alert" title="Contenu indisponible" action={<Link className="btn btn-secondary" to="/notifications">Voir mes notifications</Link>}>
        Ce contenu a été supprimé, masqué ou n'est plus accessible.
      </EmptyState>
    </main>
  );
}

// ---------- Push : explication avant la demande d'autorisation ----------

const DISMISS_KEY = "fsm.push-banner-dismissed";

function readDismissed(): boolean {
  try { return localStorage.getItem(DISMISS_KEY) === "1"; } catch { return false; }
}

/** Bandeau discret dans la liste : proposé tant que cet appareil n'est pas abonné (et pas écarté). */
function PushBanner() {
  const status = usePushStatus();
  const key = useQuery({ queryKey: ["notifications", "push-key"], queryFn: () => call(api.GET("/api/push/key")), staleTime: Infinity });
  const [dismissed, setDismissed] = useState(readDismissed);
  const [explain, setExplain] = useState(false);
  const iosBrowser = isIos() && !isStandalone();
  if (dismissed || !key.data?.publicKey || !status.data || status.data.subscribed || status.data.permission === "denied") return null;
  if (!pushSupported() && !iosBrowser) return null;
  const dismiss = () => { try { localStorage.setItem(DISMISS_KEY, "1"); } catch { /* navigation privée */ } setDismissed(true); };
  return (
    <div className="nf-banner">
      <IconAvatar icon="bell" size={36} />
      <p><strong>Ne rate pas l'essentiel.</strong> Reçois les demandes, réponses et rappels sur cet appareil.</p>
      <div className="nf-banner-actions">
        <Button size="small" onClick={() => setExplain(true)}>Activer</Button>
        <button type="button" className="icon-btn" aria-label="Plus tard" onClick={dismiss}><Icon name="x" size={16} /></button>
      </div>
      {explain && <PushExplainer onClose={() => setExplain(false)} />}
    </div>
  );
}

/** Écran d'explication, puis la demande d'autorisation du navigateur (après le clic seulement). */
export function PushExplainer({ onClose }: { onClose: () => void }) {
  const queryClient = useQueryClient();
  const enable = useMutation({
    mutationFn: enablePush,
    onSuccess: () => { toast("Notifications activées sur cet appareil."); void queryClient.invalidateQueries({ queryKey: ["notifications"] }); onClose(); },
  });
  if (isIos() && !isStandalone()) {
    return (
      <Modal title="Sur iPhone : installe d'abord myFsm" onClose={onClose} footer={<Button variant="secondary" onClick={onClose}>J'ai compris</Button>}>
        <p className="muted">Sur iPhone et iPad, les notifications ne fonctionnent que depuis l'application installée sur l'écran d'accueil (iOS 16.4 ou plus).</p>
        <ol className="nf-steps">
          <li>Ouvre myFsm dans <strong>Safari</strong>.</li>
          <li>Touche le bouton <strong>Partager</strong> (le carré avec une flèche vers le haut).</li>
          <li>Choisis <strong>Sur l'écran d'accueil</strong>, puis <strong>Ajouter</strong>.</li>
          <li>Ouvre myFsm depuis l'écran d'accueil et active les notifications ici.</li>
        </ol>
      </Modal>
    );
  }
  return (
    <Modal title="Activer les notifications" onClose={onClose}
      footer={<><Button variant="secondary" onClick={onClose}>Plus tard</Button><Button loading={enable.isPending} onClick={() => enable.mutate()}>Continuer</Button></>}>
      <p>Ton navigateur va te demander l'autorisation. Par défaut, tu recevras seulement :</p>
      <ul className="nf-explain">
        <li><Icon name="group" size={18} /> les demandes de connexion et les invitations ;</li>
        <li><Icon name="chat" size={18} /> les commentaires et les réponses ;</li>
        <li><Icon name="feed" size={18} /> les annonces importantes ;</li>
        <li><Icon name="clock" size={18} /> les rappels d'événements.</li>
      </ul>
      <p className="muted small">Rien entre 22:00 et 07:00 (modifiable), 10 notifications par heure au plus. Le contenu des groupes secrets n'apparaît jamais sur l'écran verrouillé. Tout se règle dans Paramètres → Notifications.</p>
      <ErrorAlert error={enable.error} />
    </Modal>
  );
}

// ---------- Paramètres → Notifications ----------

const ORDER: NotificationCategory[] = ["DemandesConnexion", "Commentaires", "Invitations", "ActiviteReseau", "CoursDevoirs", "CoursContenu", "ClubsGroupes", "Annonces", "AnnoncesImportantes", "Rappels", "Moderation", "Compte"];

export function NotificationSettingsSection() {
  const queryClient = useQueryClient();
  const settings = useQuery({ queryKey: ["notifications", "settings"], queryFn: () => call(api.GET("/api/notifications/settings")) });
  const status = usePushStatus();
  const devices = useQuery({
    queryKey: ["notifications", "devices", status.data?.endpoint ?? ""],
    queryFn: () => call(api.GET("/api/push/subscriptions", { params: { query: { current: status.data?.endpoint ?? undefined } } })),
    enabled: !!status.data,
  });
  const mutes = useMutes();
  const [explain, setExplain] = useState(false);
  const save = useMutation({
    mutationFn: (body: { modes: Record<string, DeliveryMode>; quietEnabled: boolean; quietStart: string; quietEnd: string }) =>
      call(api.PUT("/api/notifications/settings", { body })),
    onSuccess: (s) => { queryClient.setQueryData(["notifications", "settings"], s); toast("Réglage enregistré."); },
  });
  const off = useMutation({
    mutationFn: disablePush,
    onSuccess: () => { toast("Notifications push désactivées sur cet appareil."); void queryClient.invalidateQueries({ queryKey: ["notifications"] }); },
  });
  const removeDevice = useMutation({
    mutationFn: (id: string) => call(api.DELETE("/api/push/subscriptions/{id}", { params: { path: { id } } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["notifications", "devices"] }),
  });
  const unmute = useMutation({
    mutationFn: (key: string) => call(api.DELETE("/api/notifications/mutes/{key}", { params: { path: { key } } })),
    onSuccess: () => { toast("Notifications réactivées."); void queryClient.invalidateQueries({ queryKey: ["notifications", "mutes"] }); },
  });

  const s = settings.data;
  const current = save.isPending && save.variables ? save.variables : s && {
    modes: Object.fromEntries(s.categories.map((c) => [c.category, c.mode])), quietEnabled: s.quietEnabled, quietStart: s.quietStart, quietEnd: s.quietEnd,
  };
  const iosBrowser = isIos() && !isStandalone();

  return (
    <section className="card settings-card" id="notifications">
      <h2>Notifications</h2>
      {!s || !current ? (settings.isError ? <ErrorAlert error={settings.error} /> : <SkeletonRows count={3} avatar={false} />) : (
        <>
          <h3 className="nf-sub">Sur cet appareil</h3>
          <ul className="settings-list">
            <li>
              <span>
                <strong className="nf-device-state">{status.data?.subscribed ? "Notifications push activées" : "Notifications push désactivées"}</strong>
                <span className="muted small nf-block">
                  {!s.pushAvailable ? "Le push n'est pas encore configuré sur ce serveur."
                    : status.data?.permission === "denied" ? "Bloquées dans les réglages du navigateur : autorise myFsm pour les recevoir."
                      : iosBrowser ? "Sur iPhone, installe d'abord myFsm sur l'écran d'accueil."
                        : !pushSupported() ? "Ce navigateur ne prend pas en charge les notifications push."
                          : "Les notifications restent toujours visibles dans la cloche."}
                </span>
              </span>
              {s.pushAvailable && (status.data?.subscribed
                ? <Button size="small" variant="secondary" loading={off.isPending} onClick={() => off.mutate()}>Désactiver</Button>
                : (pushSupported() || iosBrowser) && status.data?.permission !== "denied" && <Button size="small" onClick={() => setExplain(true)}>{iosBrowser ? "Comment faire" : "Activer"}</Button>)}
            </li>
          </ul>

          <h3 className="nf-sub">Par catégorie</h3>
          <ul className="settings-list nf-categories">
            {ORDER.map((category) => {
              const c = s.categories.find((x) => x.category === category);
              if (!c) return null;
              const [label, help] = CATEGORY_LABELS[category];
              return (
                <li key={category}>
                  <span className="nf-cat-text"><strong>{label}</strong><span className="muted small nf-block">{help}{!c.canDisable && " Toujours dans l'appli."}</span></span>
                  <select aria-label={`Mode pour ${label}`} value={current.modes[category] ?? c.mode}
                    onChange={(e) => save.mutate({ ...current, modes: { ...current.modes, [category]: e.target.value as DeliveryMode } })}>
                    {(["Push", "Appli", "Desactive"] as DeliveryMode[]).filter((m) => c.canDisable || m !== "Desactive").map((m) => <option key={m} value={m}>{MODE_LABELS[m]}</option>)}
                  </select>
                </li>
              );
            })}
          </ul>

          <h3 className="nf-sub">Heures calmes</h3>
          <ul className="settings-list">
            <li>
              <label className="nf-check"><input type="checkbox" checked={current.quietEnabled} onChange={(e) => save.mutate({ ...current, quietEnabled: e.target.checked })} />
                <span>Pas de push pendant les heures calmes <span className="muted small nf-block">Heure de Tunis. Une annonce importante publiée pendant ces heures arrive à leur fin, si elle est toujours visible.</span></span></label>
            </li>
            {current.quietEnabled && (
              <li className="nf-quiet">
                <label className="field">De <input type="time" value={current.quietStart} onChange={(e) => e.target.value && save.mutate({ ...current, quietStart: e.target.value })} /></label>
                <label className="field">à <input type="time" value={current.quietEnd} onChange={(e) => e.target.value && save.mutate({ ...current, quietEnd: e.target.value })} /></label>
              </li>
            )}
          </ul>

          {devices.data && devices.data.length > 0 && (
            <>
              <h3 className="nf-sub">Appareils qui reçoivent le push</h3>
              <ul className="settings-list">
                {devices.data.map((d) => (
                  <li key={d.id}>
                    <span><strong>{d.label ?? "Appareil"}</strong>{d.thisDevice && <span className="badge nf-this">Cet appareil</span>}
                      <span className="muted small nf-block">{d.lastSuccessAt ? `Dernier envoi ${formatRelative(d.lastSuccessAt)}` : `Ajouté ${formatRelative(d.createdAt)}`}</span></span>
                    <Button size="small" variant="secondary" loading={removeDevice.isPending && removeDevice.variables === d.id}
                      onClick={() => (d.thisDevice ? off.mutate() : removeDevice.mutate(d.id))}>Retirer</Button>
                  </li>
                ))}
              </ul>
            </>
          )}

          {mutes.data && mutes.data.length > 0 && (
            <>
              <h3 className="nf-sub">Notifications coupées</h3>
              <ul className="settings-list">
                {mutes.data.map((m) => (
                  <li key={m.key}>
                    <span><Icon name="bellOff" size={16} /> {m.label}</span>
                    <Button size="small" variant="secondary" loading={unmute.isPending && unmute.variables === m.key} onClick={() => unmute.mutate(m.key)}>Réactiver</Button>
                  </li>
                ))}
              </ul>
            </>
          )}
          <p className="muted small">Aucune notification par e-mail. Les notifications sont conservées 90 jours.</p>
          <ErrorAlert error={save.error ?? off.error ?? removeDevice.error ?? unmute.error} />
        </>
      )}
      {explain && <PushExplainer onClose={() => setExplain(false)} />}
    </section>
  );
}
