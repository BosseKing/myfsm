import { useEffect, useState } from "react";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call, type Schemas } from "../../api/client";
import { useCurrentUser } from "../../auth/session";
import { groupTreeQuery } from "../../components/GroupPicker";
import { Button, ErrorAlert, SelectField, TextField } from "../../components/ui";
import { EmptyState, SkeletonRows, toast } from "../../components/Feedback";
import { Menu } from "../../components/Menu";
import { PersonAvatar } from "../../components/Social";
import "./admin.css";
import { formatDate, formatDateTime, roleLabels, statusLabels, verificationLabels } from "../../format";
import { confirmAction } from "../../components/Feedback";
import { PeopleLimitsPanel } from "../../search/AdminPeopleLimits";
import { PostingSuspensionModal, useLiftSuspension, usePostingSuspensions } from "../../network/AdminNetwork";

type User = Schemas["AdminUserResponse"];
type Role = Schemas["UserRole"];
type Status = Schemas["UserStatus"];

const PAGE_SIZE = 20;

function useDebounced<T>(value: T, delay = 300) {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay);
    return () => clearTimeout(timer);
  }, [value, delay]);
  return debounced;
}

export function AdminUsersPage() {
  const [search, setSearch] = useState("");
  const [role, setRole] = useState<Role | "">("");
  const [status, setStatus] = useState<Status | "">("");
  const [verified, setVerified] = useState<"" | "true" | "false">("");
  const [groupId, setGroupId] = useState("");
  const [page, setPage] = useState(1);
  const debouncedSearch = useDebounced(search.trim());

  useEffect(() => setPage(1), [debouncedSearch, role, status, verified, groupId]);

  const query = {
    Search: debouncedSearch || undefined,
    Role: role || undefined,
    Status: status || undefined,
    Verified: verified === "" ? undefined : verified === "true",
    GroupId: groupId || undefined,
    Page: page,
    PageSize: PAGE_SIZE,
  };

  const users = useQuery({
    queryKey: ["admin", "users", query],
    queryFn: () => call(api.GET("/api/admin/users", { params: { query } })),
    placeholderData: keepPreviousData,
  });

  const tree = useQuery(groupTreeQuery);
  const groups = (tree.data?.programs ?? [])
    .flatMap((p) => p.levels.flatMap((l) => l.tds.flatMap((td) => td.tps)))
    .concat(tree.data?.unclassified.map((g) => ({ ...g, tp: null })) ?? [])
    .sort((a, b) => a.fullName.localeCompare(b.fullName));

  const totalPages = users.data ? Math.max(1, Math.ceil(users.data.totalCount / PAGE_SIZE)) : 1;

  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Comptes</h1>
          <p className="muted">{users.data ? `${users.data.totalCount} compte${users.data.totalCount > 1 ? "s" : ""}` : "Étudiants, délégués, enseignants et administrateurs."}</p>
        </div>
      </header>

      <PeopleLimitsPanel onPick={(name) => setSearch(name)} />

      <div className="user-filters">
        <TextField className="search" label="Recherche" type="search" placeholder="Nom, e-mail…" value={search}
          onChange={(e) => setSearch(e.target.value)} />
        <SelectField label="Rôle" value={role} onChange={(e) => setRole(e.target.value as Role | "")}>
          <option value="">Tous</option>
          {(Object.keys(roleLabels) as Role[]).map((r) => <option key={r} value={r}>{roleLabels[r]}</option>)}
        </SelectField>
        <SelectField label="État" value={status} onChange={(e) => setStatus(e.target.value as Status | "")}>
          <option value="">Tous</option>
          {(Object.keys(statusLabels) as Status[]).map((s) => <option key={s} value={s}>{statusLabels[s]}</option>)}
        </SelectField>
        <SelectField label="Vérification" value={verified} onChange={(e) => setVerified(e.target.value as typeof verified)}>
          <option value="">Tous</option>
          <option value="true">Vérifiés</option>
          <option value="false">Non vérifiés</option>
        </SelectField>
        <SelectField label="Classe" value={groupId} onChange={(e) => setGroupId(e.target.value)}>
          <option value="">Toutes</option>
          {groups.map((g) => <option key={g.groupId} value={g.groupId}>{g.fullName}</option>)}
        </SelectField>
      </div>

      {users.isPending ? (
        <SkeletonRows count={6} />
      ) : users.isError ? (
        <ErrorAlert error={users.error} />
      ) : (
        <>
          {users.data.items.length === 0 ? (
            <EmptyState icon="users" title="Aucun compte ne correspond">Change la recherche ou les filtres.</EmptyState>
          ) : (
            <ul className="row-list" aria-busy={users.isFetching}>
              {users.data.items.map((u) => <UserRow key={u.id} user={u} />)}
            </ul>
          )}
          {totalPages > 1 && (
            <nav className="pagination" aria-label="Pages">
              <Button variant="secondary" size="small" disabled={page <= 1} onClick={() => setPage(page - 1)}>← Précédent</Button>
              <span className="muted small">Page {page} / {totalPages}</span>
              <Button variant="secondary" size="small" disabled={page >= totalPages} onClick={() => setPage(page + 1)}>Suivant →</Button>
            </nav>
          )}
        </>
      )}
    </main>
  );
}

function UserRow({ user }: { user: User }) {
  const me = useCurrentUser();
  const queryClient = useQueryClient();
  const isStudent = user.role === "Etudiant" || user.role === "Delegue";
  const path = { params: { path: { userId: user.id } } };
  const name = `${user.firstName} ${user.lastName}`;
  const suspensions = usePostingSuspensions();
  const ban = suspensions.data?.find((s) => s.userId === user.id);
  const [suspending, setSuspending] = useState(false);
  const lift = useLiftSuspension(name);

  const action = useMutation({
    mutationFn: async (kind: "verify" | "unverify" | "suspend" | "reactivate" | "invite" | "promote" | "demote") => {
      switch (kind) {
        case "verify": await call(api.POST("/api/admin/users/{userId}/verify", path)); return "Compte validé.";
        case "unverify": await call(api.POST("/api/admin/users/{userId}/unverify", path)); return "Vérification retirée, sessions fermées.";
        case "suspend": await call(api.POST("/api/admin/users/{userId}/suspend", path)); return "Compte suspendu, sessions fermées.";
        case "reactivate": await call(api.POST("/api/admin/users/{userId}/reactivate", path)); return "Compte réactivé.";
        case "invite": await call(api.POST("/api/admin/users/{userId}/invitation", path)); return "Nouvelle invitation envoyée.";
        case "promote":
        case "demote":
          await call(api.PUT("/api/admin/users/{userId}/role", { ...path, body: { role: kind === "promote" ? "Delegue" : "Etudiant" } }));
          return kind === "promote" ? "Nommé délégué (effectif à sa prochaine connexion)." : "Repassé étudiant.";
      }
    },
    onSuccess: (message) => {
      toast(`${name} : ${message}`);
      void queryClient.invalidateQueries({ queryKey: ["admin", "users"] });
    },
  });

  const run = async (kind: Parameters<typeof action.mutate>[0], confirmation?: string) => {
    if (confirmation && !(await confirmAction({ title: confirmation, danger: /suspend|supprim|retir/i.test(confirmation) }))) return;
    action.mutate(kind);
  };
  const busy = (kind: string) => action.isPending && action.variables === kind;

  // Une seule action principale, selon la situation ; le reste dans le menu ⋯.
  const primary = isStudent && !user.isVerified && user.status === "Active"
    ? <Button size="small" loading={busy("verify")} onClick={() => void run("verify")}>Valider</Button>
    : user.status === "Suspended"
      ? <Button size="small" variant="secondary" loading={busy("reactivate")} onClick={() => void run("reactivate")}>Réactiver</Button>
      : user.status === "PendingInvitation"
        ? <Button size="small" variant="secondary" loading={busy("invite")} onClick={() => void run("invite")}>Renvoyer l'invitation</Button>
        : null;

  return (
    <li className="row-item">
      <PersonAvatar name={name} size={40} />
      <div className="row-main">
        <p className="row-title"><strong>{name}</strong>
          <span className="badge badge-primary">{roleLabels[user.role]}</span>
          {user.status !== "Active" && <span className={`badge ${user.status === "Suspended" ? "badge-danger" : "badge-warning"}`}>{statusLabels[user.status]}</span>}
          {isStudent && (user.isVerified
            ? <span className="badge badge-success" title={user.verificationMethod ? verificationLabels[user.verificationMethod] : undefined}>Vérifié</span>
            : <span className="badge badge-warning">Non vérifié</span>)}
          {user.mustReselectGroup && <span className="badge badge-warning">Classe à rechoisir</span>}
          {ban && <span className="badge badge-warning" title={ban.reason ?? undefined}>Publication suspendue jusqu'au {formatDate(ban.until)}</span>}
        </p>
        <p className="row-sub">{user.email}{user.universityEmail && ` · ${user.universityEmail}`}</p>
        <p className="row-sub">
          {user.group ? `${user.group.fullName} · ` : ""}Inscrit le {formatDate(user.createdAt)}
          {user.lastLoginAt && ` · Vu ${formatDateTime(user.lastLoginAt)}`}
        </p>
        <ErrorAlert error={action.error} />
      </div>
      <div className="row-actions">
        {primary}
        <Menu label={`Actions pour ${name}`} items={[
          user.role === "Etudiant" && { label: "Nommer délégué", icon: "users", onSelect: () => void run("promote") },
          user.role === "Delegue" && { label: "Retirer délégué", icon: "users", onSelect: () => void run("demote") },
          isStudent && user.isVerified && { label: "Retirer la vérification", icon: "shield", danger: true,
            onSelect: () => void run("unverify", `Retirer la vérification de ${name} ? Il repasse en accès limité${user.role === "Delegue" ? " et n'est plus délégué" : ""} ; ses sessions seront fermées.`) },
          user.status === "PendingInvitation" && primary === null && { label: "Renvoyer l'invitation", icon: "mail", onSelect: () => void run("invite") },
          user.status === "Active" && user.id !== me.id && user.role !== "Admin" && !ban && { label: "Suspendre la publication", icon: "clock", onSelect: () => setSuspending(true) },
          ban && { label: "Lever la suspension de publication", icon: "check", onSelect: () => lift.mutate(user.id) },
          user.status === "Active" && user.id !== me.id && {
            label: "Suspendre le compte", icon: "x", danger: true,
            onSelect: () => void run("suspend", `Suspendre le compte de ${name} ? Ses sessions seront fermées.`),
          },
        ]} />
      </div>
      {suspending && <PostingSuspensionModal userId={user.id} name={name} onClose={() => setSuspending(false)} />}
    </li>
  );
}
