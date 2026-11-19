import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call, type Schemas } from "../../api/client";
import { Alert, Button, ErrorAlert, PageHeader, SelectField, TextField } from "../../components/ui";
import { formatDate, roleLabels, UNIVERSITY_DOMAIN } from "../../format";
import { SkeletonRows } from "../../components/Feedback";

const empty = { firstName: "", lastName: "", email: "", role: "Enseignant" as "Enseignant" | "Admin" };

export function AdminInvitePage() {
  const queryClient = useQueryClient();
  const [form, setForm] = useState(empty);
  const [invited, setInvited] = useState<Schemas["AdminUserResponse"] | null>(null);

  const invite = useMutation({
    mutationFn: () => call(api.POST("/api/admin/users", { body: form })),
    onSuccess: (user) => {
      setInvited(user);
      setForm(empty);
      void queryClient.invalidateQueries({ queryKey: ["admin", "users"] });
    },
  });

  const pending = useQuery({
    queryKey: ["admin", "users", { Status: "PendingInvitation" }],
    queryFn: () => call(api.GET("/api/admin/users", { params: { query: { Status: "PendingInvitation", PageSize: 50 } } })),
  });

  const resend = useMutation({
    mutationFn: (userId: string) => call(api.POST("/api/admin/users/{userId}/invitation", { params: { path: { userId } } })),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    setInvited(null);
    invite.mutate();
  };
  const isUniversity = form.email.trim().toLowerCase().endsWith(`@${UNIVERSITY_DOMAIN}`);

  return (
    <main className="page">
      <PageHeader title="Invitations">
        Les enseignants et les administrateurs sont créés sur invitation : ils reçoivent un lien (valable 7 jours) pour
        choisir leur mot de passe.
      </PageHeader>

      <div className="grid-2">
        <form className="card form" onSubmit={submit} noValidate>
          <h2>Inviter</h2>
          {invited && (
            <Alert kind="success">
              Invitation envoyée à <strong>{invited.email}</strong> ({roleLabels[invited.role]}).
            </Alert>
          )}
          <ErrorAlert error={invite.error} />
          <div className="row">
            <TextField label="Prénom" value={form.firstName} onChange={(e) => setForm({ ...form, firstName: e.target.value })} required />
            <TextField label="Nom" value={form.lastName} onChange={(e) => setForm({ ...form, lastName: e.target.value })} required />
          </div>
          <TextField label="E-mail personnel" type="email" inputMode="email" value={form.email}
            onChange={(e) => setForm({ ...form, email: e.target.value })} required
            hint={isUniversity ? `L'adresse @${UNIVERSITY_DOMAIN} n'est pas acceptée comme e-mail de connexion.` : undefined} />
          <SelectField label="Rôle" value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as typeof form.role })}>
            <option value="Enseignant">Enseignant</option>
            <option value="Admin">Administrateur</option>
          </SelectField>
          <Button type="submit" loading={invite.isPending}
            disabled={!form.firstName || !form.lastName || !form.email || isUniversity}>
            Envoyer l'invitation
          </Button>
        </form>

        <section className="card">
          <h2>En attente d'activation</h2>
          <ErrorAlert error={resend.error} />
          {resend.isSuccess && <Alert kind="success">Nouveau lien envoyé (l'ancien ne fonctionne plus).</Alert>}
          {pending.isPending ? (
            <SkeletonRows count={3} />
          ) : pending.isError ? (
            <ErrorAlert error={pending.error} />
          ) : pending.data.items.length === 0 ? (
            <p className="muted">Aucune invitation en attente.</p>
          ) : (
            <ul className="list" style={{ marginTop: ".75rem" }}>
              {pending.data.items.map((u) => (
                <li key={u.id} className="list-item">
                  <div className="grow">
                    <strong>{u.firstName} {u.lastName}</strong>
                    <div className="muted small">{u.email} · {roleLabels[u.role]} · invité le {formatDate(u.createdAt)}</div>
                  </div>
                  <Button size="small" variant="secondary" loading={resend.isPending && resend.variables === u.id}
                    onClick={() => resend.mutate(u.id)}>
                    Renvoyer
                  </Button>
                </li>
              ))}
            </ul>
          )}
          <p className="small muted" style={{ marginTop: ".75rem" }}>
            Tous les comptes : <Link to="/admin/comptes">page Comptes</Link>.
          </p>
        </section>
      </div>
    </main>
  );
}
