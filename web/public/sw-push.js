/* Notifications push de myFsm (chargé par le service worker généré, via workbox importScripts).
   Le texte arrive déjà neutre pour les groupes secrets : rien de confidentiel n'est affiché sur l'écran verrouillé. */
self.addEventListener("push", (event) => {
  let data = {};
  try { data = event.data ? event.data.json() : {}; } catch { data = {}; }
  const title = data.title || "myFsm";
  event.waitUntil(self.registration.showNotification(title, {
    body: data.body || "Tu as une nouvelle notification.",
    tag: data.tag || undefined,
    renotify: !!data.tag,
    icon: "/pwa-192.png",
    badge: "/pwa-192.png",
    lang: "fr",
    data: { url: data.url || "/notifications" },
  }));
});

self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  const url = new URL((event.notification.data && event.notification.data.url) || "/notifications", self.location.origin).href;
  event.waitUntil((async () => {
    const windows = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
    for (const client of windows) {
      if (new URL(client.url).origin === self.location.origin && "focus" in client) {
        await client.focus();
        if ("navigate" in client) await client.navigate(url).catch(() => undefined);
        return;
      }
    }
    await self.clients.openWindow(url);
  })());
});

// Abonnement renouvelé par le navigateur : l'application le réenregistre à la prochaine ouverture.
self.addEventListener("pushsubscriptionchange", () => undefined);
