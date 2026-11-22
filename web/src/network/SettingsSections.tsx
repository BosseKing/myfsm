import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { confirmAction, toast } from "../components/Feedback";
import { Button, ErrorAlert } from "../components/ui";
import { CONNECTION_VISIBILITIES, REQUEST_POLICIES, useMyProfile, useNetworkAllowed, type ConnectionsVisibility, type RequestPolicy } from "./network";
import { PeopleRows } from "./posts";

/** Réseau : qui peut m'envoyer une demande, qui voit mes connexions (appliqué aussitôt). */
export function NetworkPrivacy() {
  const allowed = useNetworkAllowed();
  const me = useMyProfile();
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: (body: { requestPolicy: RequestPolicy; connectionsVisibility: ConnectionsVisibility }) => call(api.PUT("/api/me/profile/privacy", { body })),
    onSuccess: (p) => { queryClient.setQueryData(["network", "me"], p); toast("Réglage enregistré."); },
  });
  if (!allowed || !me.data?.privacy) return null;
  const current = save.isPending && save.variables ? save.variables : me.data.privacy;
  return (
    <div className="net-privacy">
      <label className="field">
        <span>Qui peut m'envoyer une demande de connexion</span>
        <select value={current.requestPolicy} onChange={(e) => save.mutate({ ...current, requestPolicy: e.target.value as RequestPolicy })}>
          {REQUEST_POLICIES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
      </label>
      <label className="field">
        <span>Qui voit la liste de mes connexions</span>
        <select value={current.connectionsVisibility} onChange={(e) => save.mutate({ ...current, connectionsVisibility: e.target.value as ConnectionsVisibility })}>
          {CONNECTION_VISIBILITIES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
        <span className="hint">« Moi seul » : les autres voient seulement le nombre de connexions en commun, sans noms ni photos.</span>
      </label>
      <ErrorAlert error={save.error} />
    </div>
  );
}

/** Comptes bloqués, avec « Débloquer ». */
export function BlockedAccounts() {
  const allowed = useNetworkAllowed();
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: ["network", "blocks"], queryFn: () => call(api.GET("/api/blocks")), enabled: allowed });
  const unblock = useMutation({
    mutationFn: (userId: string) => call(api.DELETE("/api/blocks/{userId}", { params: { path: { userId } } })),
    onSuccess: () => { toast("Compte débloqué."); void queryClient.invalidateQueries({ queryKey: ["network"] }); void queryClient.invalidateQueries({ queryKey: ["feed"] }); },
  });
  if (!allowed) return null;
  return (
    <section className="card settings-card">
      <h2>Comptes bloqués</h2>
      <p className="muted small settings-help">Vous ne voyez plus vos profils, publications et commentaires respectifs, et aucune demande de connexion n'est possible.</p>
      {list.data && (
        <PeopleRows people={list.data} empty="Aucun compte bloqué."
          actions={(p) => (
            <Button size="small" variant="secondary" loading={unblock.isPending && unblock.variables === p.userId}
              onClick={() => void confirmAction({ title: `Débloquer ${p.name} ?` }).then((ok) => { if (ok) unblock.mutate(p.userId); })}>Débloquer</Button>
          )} />
      )}
      <ErrorAlert error={list.error ?? unblock.error} />
    </section>
  );
}
