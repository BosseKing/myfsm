import { useInfiniteQuery, useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";
import { useEffect, useSyncExternalStore } from "react";
import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import { api, call, refreshSession, type Schemas } from "../api/client";
import { sessionStore, useSession } from "../auth/session";
import type { IconName } from "../components/Icon";
import { toast } from "../components/Feedback";

export type NotificationItem = Schemas["NotificationDto"];
export type NotificationCategory = Schemas["NotificationCategory"];
export type DeliveryMode = Schemas["DeliveryMode"];
export type NotificationKind = Schemas["NotificationKind"];

export const CATEGORY_LABELS: Record<NotificationCategory, [string, string]> = {
  DemandesConnexion: ["Demandes de connexion", "Une personne veut se connecter avec toi, ou accepte ta demande."],
  ActiviteReseau: ["J'aime", "Les J'aime sur tes publications du réseau (regroupés)."],
  Commentaires: ["Commentaires et réponses", "Sur tes publications (réseau, clubs, groupes) et tes commentaires."],
  Invitations: ["Invitations", "Invitations à rejoindre un groupe."],
  ClubsGroupes: ["Clubs et groupes", "Nouvelles publications des clubs suivis et de tes groupes, adhésions, rôles, demandes."],
  Annonces: ["Annonces", "Nouvelles annonces qui te concernent, commentaires sur tes annonces."],
  AnnoncesImportantes: ["Annonces importantes", "Annonces marquées « Importante » (envoyées à 07:00 si publiées pendant les heures calmes)."],
  Rappels: ["Rappels d'événements", "1 heure avant un événement marqué « Ça m'intéresse »."],
  Moderation: ["Modération", "Contenu masqué ou retiré, suspension de publication, éléments à modérer."],
  Compte: ["Compte", "Vérification du compte, changement de rôle, classe à rechoisir."],
  CoursDevoirs: ["Devoirs et notes", "Nouveau devoir, note publiée, commentaire de l'enseignant sur ton rendu, prolongation."],
  CoursContenu: ["Supports et annonces des cours", "Nouveaux supports, annonces du flux d'un cours, demandes d'inscription par code."],
};

export const MODE_LABELS: Record<DeliveryMode, string> = { Push: "Push et appli", Appli: "Dans l'appli", Desactive: "Désactivé" };

/** Pictogramme quand la notification n'a pas d'auteur (annonce, rappel, modération…). */
export function kindIcon(kind: NotificationKind): IconName {
  if (kind === "Announcement" || kind.startsWith("AnnouncementComment")) return "feed";
  if (kind === "AssignmentReminder") return "clock";
  if (kind === "StorageAlert") return "alert";
  if (kind.startsWith("Assignment") || kind.startsWith("Course") || kind === "GradePublished" || kind === "SubmissionComment" || kind === "SubmissionReopened" || kind === "ExtensionGranted") return "columns";
  if (kind === "EventReminder" || kind === "ClubEvent") return "clock";
  if (kind === "ContentHidden" || kind === "ContentRemoved" || kind === "PostingSuspended" || kind === "ModerationQueue") return "flag";
  if (kind === "AccountVerified" || kind === "RoleChanged" || kind === "MustReselectGroup") return "shield";
  if (kind.startsWith("Group")) return "users";
  if (kind.startsWith("Club") || kind.startsWith("Membership") || kind === "CommunityRoleChanged") return "ribbon";
  if (kind === "PostLiked") return "like";
  return "bell";
}

// ---------- Données ----------

export function useNotificationList(unreadOnly: boolean, enabled = true) {
  return useInfiniteQuery({
    queryKey: ["notifications", "list", unreadOnly],
    queryFn: ({ pageParam }) => call(api.GET("/api/notifications", { params: { query: { unread: unreadOnly || undefined, cursor: pageParam ?? undefined } } })),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
    enabled,
  });
}

/** Compteur de la cloche : temps réel quand la connexion est ouverte, sinon toutes les 60 s. */
export function useNotificationCount(enabled: boolean) {
  const live = useRealtimeState() === "connected";
  return useQuery({
    queryKey: ["notifications", "unread"],
    queryFn: () => call(api.GET("/api/notifications/unread-count")),
    enabled,
    retry: false,
    refetchInterval: live ? false : 60_000,
    refetchOnWindowFocus: true,
  });
}

export function useNotificationActions() {
  const queryClient = useQueryClient();
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["notifications"] });
  const open = useMutation({
    mutationFn: (id: string) => call(api.POST("/api/notifications/{id}/open", { params: { path: { id } } })),
    onSettled: refresh,
  });
  const readAll = useMutation({ mutationFn: () => call(api.POST("/api/notifications/read-all")), onSuccess: refresh });
  const remove = useMutation({
    mutationFn: (id: string) => call(api.DELETE("/api/notifications/{id}", { params: { path: { id } } })),
    onSuccess: () => { toast("Notification retirée."); refresh(); },
  });
  return { open, readAll, remove };
}

// ---------- Couper les notifications d'un club, d'un groupe ou d'une publication ----------

export type MuteKey = `club:${string}` | `group:${string}` | `post:${string}` | `cpost:${string}`;

export function useMutes(enabled = true) {
  return useQuery({ queryKey: ["notifications", "mutes"], queryFn: () => call(api.GET("/api/notifications/mutes")), enabled, staleTime: 60_000 });
}

/** Élément de menu ⋯ « Couper / Réactiver les notifications ». */
export function useMuteToggle(key: MuteKey, label: string) {
  const queryClient = useQueryClient();
  const mutes = useMutes();
  const muted = !!mutes.data?.some((m) => m.key === key);
  const toggle = useMutation({
    mutationFn: () => muted
      ? call(api.DELETE("/api/notifications/mutes/{key}", { params: { path: { key } } }))
      : call(api.PUT("/api/notifications/mutes/{key}", { params: { path: { key } }, body: { label } })),
    onSuccess: () => { toast(muted ? "Notifications réactivées." : "Notifications coupées."); void queryClient.invalidateQueries({ queryKey: ["notifications", "mutes"] }); },
    onError: () => toast("Le réglage n'a pas pu être enregistré.", "error"),
  });
  return {
    item: mutes.data ? { label: muted ? "Réactiver les notifications" : "Couper les notifications", icon: (muted ? "bell" : "bellOff") as IconName, onSelect: () => toggle.mutate() } : null,
    muted,
  };
}

// ---------- Temps réel (SignalR), repli sur l'interrogation périodique ----------

type RealtimeState = "off" | "connecting" | "connected";
let realtimeState: RealtimeState = "off";
const stateListeners = new Set<() => void>();
const setState = (s: RealtimeState) => { realtimeState = s; stateListeners.forEach((l) => l()); };
const subscribeState = (l: () => void) => { stateListeners.add(l); return () => { stateListeners.delete(l); }; };

export const useRealtimeState = () => useSyncExternalStore(subscribeState, () => realtimeState);

/** Durée de vie restante du jeton (secondes), lue dans la charge utile du JWT. */
function secondsLeft(token: string): number {
  try {
    const payload = JSON.parse(atob(token.split(".")[1]!.replace(/-/g, "+").replace(/_/g, "/"))) as { exp?: number };
    return (payload.exp ?? 0) - Date.now() / 1000;
  } catch {
    return 0;
  }
}

/** Jeton frais à chaque (re)connexion : renouvelé s'il expire dans moins d'une minute. */
async function freshToken(): Promise<string> {
  const token = sessionStore.token();
  if (token && secondsLeft(token) > 60) return token;
  return (await refreshSession()) ? sessionStore.token() ?? "" : "";
}

function connect(queryClient: QueryClient): HubConnection {
  const connection = new HubConnectionBuilder()
    .withUrl("/hubs/notifications", { accessTokenFactory: freshToken })
    .withAutomaticReconnect([0, 2_000, 10_000, 30_000, 60_000])
    .configureLogging(LogLevel.None)
    .build();
  connection.on("changed", () => void queryClient.invalidateQueries({ queryKey: ["notifications"] }));
  connection.onreconnecting(() => setState("connecting"));
  connection.onreconnected(() => { setState("connected"); void queryClient.invalidateQueries({ queryKey: ["notifications"] }); });
  connection.onclose(() => setState("off")); // le compteur repasse en interrogation toutes les 60 s
  return connection;
}

/**
 * Connexion temps réel du compte connecté. Fermée à la déconnexion (et par le serveur au « logout partout »,
 * à la suspension ou au retrait de la vérification).
 */
export function useNotificationsRealtime(enabled: boolean) {
  const queryClient = useQueryClient();
  const session = useSession();
  const userId = session.status === "authenticated" ? session.user.id : null;
  useEffect(() => {
    if (!enabled || !userId) return;
    const connection = connect(queryClient);
    let stopped = false;
    setState("connecting");
    connection.start().then(() => { if (!stopped) setState("connected"); }, () => { if (!stopped) setState("off"); });
    void syncPush();
    return () => {
      stopped = true;
      setState("off");
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop();
    };
  }, [enabled, userId, queryClient]);
}

// ---------- Push (PWA) ----------

export const pushSupported = () => typeof window !== "undefined" && "serviceWorker" in navigator && "PushManager" in window && "Notification" in window;
export const isIos = () => /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
export const isStandalone = () => window.matchMedia("(display-mode: standalone)").matches || (navigator as Navigator & { standalone?: boolean }).standalone === true;

function urlBase64ToUint8Array(base64: string): Uint8Array<ArrayBuffer> {
  const padded = (base64 + "=".repeat((4 - (base64.length % 4)) % 4)).replace(/-/g, "+").replace(/_/g, "/");
  const raw = atob(padded);
  const out = new Uint8Array(new ArrayBuffer(raw.length));
  for (let i = 0; i < raw.length; i++) out[i] = raw.charCodeAt(i);
  return out;
}

const toBase64Url = (buffer: ArrayBuffer | null) =>
  buffer ? btoa(String.fromCharCode(...new Uint8Array(buffer))).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "") : "";

export async function currentSubscription(): Promise<PushSubscription | null> {
  if (!pushSupported()) return null;
  const registration = await navigator.serviceWorker.getRegistration();
  return (await registration?.pushManager.getSubscription()) ?? null;
}

function deviceLabel(): string {
  const ua = navigator.userAgent;
  const os = /iPhone|iPad/.test(ua) ? "iPhone" : /Android/.test(ua) ? "Android" : /Mac/.test(ua) ? "Mac" : /Windows/.test(ua) ? "Windows" : /Linux/.test(ua) ? "Linux" : "Appareil";
  const browser = /Edg\//.test(ua) ? "Edge" : /Firefox\//.test(ua) ? "Firefox" : /Chrome\//.test(ua) ? "Chrome" : /Safari\//.test(ua) ? "Safari" : "Navigateur";
  return `${browser} · ${os}`;
}

/** Demandée uniquement après un geste de l'utilisateur (bouton « Activer »). */
export async function enablePush(): Promise<void> {
  const { publicKey } = await call(api.GET("/api/push/key"));
  if (!publicKey) throw new Error("Le push n'est pas configuré sur ce serveur.");
  const permission = await Notification.requestPermission();
  if (permission !== "granted") throw new Error(permission === "denied"
    ? "Les notifications sont bloquées pour myFsm dans les réglages du navigateur."
    : "Autorisation non accordée.");
  const registration = await navigator.serviceWorker.ready;
  const subscription = (await registration.pushManager.getSubscription())
    ?? await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: urlBase64ToUint8Array(publicKey) });
  await call(api.POST("/api/push/subscriptions", {
    body: { endpoint: subscription.endpoint, p256dh: toBase64Url(subscription.getKey("p256dh")), auth: toBase64Url(subscription.getKey("auth")), label: deviceLabel() },
  }));
}

/** Au démarrage : réenregistre l'abonnement de cet appareil (clés renouvelées par le navigateur). Jamais de demande d'autorisation ici. */
async function syncPush(): Promise<void> {
  try {
    if (!pushSupported() || Notification.permission !== "granted") return;
    const subscription = await currentSubscription();
    if (!subscription) return;
    await call(api.POST("/api/push/subscriptions", {
      body: { endpoint: subscription.endpoint, p256dh: toBase64Url(subscription.getKey("p256dh")), auth: toBase64Url(subscription.getKey("auth")), label: deviceLabel() },
    }));
  } catch { /* hors ligne : nouvel essai au prochain démarrage */ }
}

export async function disablePush(): Promise<void> {
  const subscription = await currentSubscription();
  if (!subscription) return;
  await call(api.POST("/api/push/subscriptions/remove", { body: { endpoint: subscription.endpoint } })).catch(() => undefined);
  await subscription.unsubscribe().catch(() => false);
}

/** Abonnement push de cet appareil (null = pas encore vérifié). */
export function usePushStatus() {
  return useQuery({
    queryKey: ["notifications", "push-status"],
    queryFn: async () => {
      const subscription = await currentSubscription();
      return { subscribed: !!subscription && Notification.permission === "granted", permission: pushSupported() ? Notification.permission : "unsupported" as const, endpoint: subscription?.endpoint ?? null };
    },
    staleTime: 60_000,
  });
}
