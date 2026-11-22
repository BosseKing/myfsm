import { useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { ApiError } from "../api/errors";
import { isStudent } from "../auth/session";
import { useApplyAuth } from "../auth/useAuthActions";
import { useMe } from "../auth/useMe";
import { GroupPicker } from "../components/GroupPicker";
import { Alert, Button, ErrorAlert, PageHeader } from "../components/ui";
import { formatDate } from "../format";

export function ChangeGroupPage() {
  const user = useMe();
  const applyAuth = useApplyAuth();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [groupId, setGroupId] = useState<string | null>(null);
  const forced = user.mustReselectGroup;

  const change = useMutation({
    mutationFn: () => call(api.PUT("/api/me/group", { body: { groupId: groupId! } })),
    onSuccess: (auth) => {
      applyAuth(auth);
      void queryClient.invalidateQueries({ queryKey: ["delegate"] });
      navigate("/", { replace: true, state: { notice: `Classe enregistrée : ${auth.user.group?.fullName ?? ""}.` } });
    },
  });

  if (!isStudent(user)) return <Navigate to="/" replace />;

  const submit = (e: FormEvent) => {
    e.preventDefault();
    change.mutate();
  };
  const unchanged = !forced && groupId === user.group?.id;
  const tooSoon = change.error instanceof ApiError && change.error.code === "group_change_too_soon";

  return (
    <main className="page page-narrow">
      <PageHeader title={forced ? "Choisissez votre classe" : "Changer de classe"} />
      <form className="card form" onSubmit={submit} noValidate>
        {forced ? (
          <Alert kind="warning">
            <strong>Nouvelle année universitaire.</strong> Indiquez votre classe pour continuer à utiliser myFsm.
            {user.group && <> Votre classe précédente était {user.group.fullName}.</>}
          </Alert>
        ) : !user.canChangeGroup ? (
          <Alert kind="warning">
            Vous avez déjà changé de classe récemment. Prochain changement possible le{" "}
            {formatDate(user.nextGroupChangeAllowedAt)}.
          </Alert>
        ) : (
          <p className="muted">
            Classe actuelle : <strong>{user.group?.fullName ?? "aucune"}</strong>. Après les 24 h suivant l'inscription,
            un seul changement est possible par période de 30 jours.
            {user.role === "Delegue" && " En tant que délégué, changer de classe vous fera repasser étudiant."}
          </p>
        )}

        {tooSoon ? (
          <Alert kind="error">
            Changement refusé : prochain changement possible le{" "}
            {formatDate(String((change.error as ApiError).extensions.nextAllowedAt ?? ""))}.
          </Alert>
        ) : (
          <ErrorAlert error={change.error} />
        )}

        <GroupPicker value={groupId} onChange={setGroupId} initialGroupId={user.group?.id} />

        <div className="actions">
          <Button type="submit" loading={change.isPending}
            disabled={!groupId || unchanged || (!forced && !user.canChangeGroup)}>
            {forced ? "Confirmer ma classe" : "Changer de classe"}
          </Button>
          {!forced && <Link className="btn btn-secondary" to="/parametres">Annuler</Link>}
        </div>
      </form>
    </main>
  );
}
