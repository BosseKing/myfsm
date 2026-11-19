import { useEffect, useState } from "react";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call, type Schemas } from "../../api/client";
import { useCurrentUser } from "../../auth/session";
import { groupTreeQuery } from "../../components/GroupPicker";
import { Alert, Button, ErrorAlert, Loading, PageHeader, SelectField, TextField } from "../../components/ui";
import { formatDate, formatDateTime, roleLabels, statusLabels, verificationLabels } from "../../format";
import { confirmAction } from "../../components/Feedback";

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
    <main className="page">
      <PageHeader title="Comptes" />

      <div className="toolbar">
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
        <Loading />
      ) : users.isError ? (
        <ErrorAlert error={users.error} />
      ) : (
        <>
          <p className="muted small">{users.data.totalCount} compte(s)</p>
          {users.data.items.length === 0 ? (
            <p className="empty card">Aucun compte ne correspond.</p>
          ) : (
            <ul className="list" aria-busy={users.isFetching}>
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
  const [notice, setNotice] = useState<string | null>(null);
  const isStudent = user.role === "Etudiant" || user.role === "Delegue";
  const path = { params: { path: { userId: user.id } } };

  const action = useMutation({
    mutationFn: async (kind: "verify" | "suspend" | "reactivate" | "invite" | "promote" | "demote") => {
      switch (kind) {
        case "verify": await call(api.POST("/api/admin/users/{userId}/verify", path)); return "Compte validé.";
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
      setNotice(message);
      void queryClient.invalidateQueries({ queryKey: ["admin", "users"] });
    },
    onError: () => setNotice(null),
  });

  const run = async (kind: Parameters<typeof action.mutate>[0], confirmation?: string) => {
    if (confirmation && !(await confirmAction({ title: confirmation, danger: /suspend|supprim|retir/i.test(confirmation) }))) return;
    action.mutate(kind);
  };
  const busy = (kind: string) => action.isPending && action.variables === kind;

  return (
    <li className="list-item">
      <div className="grow">
        <strong>{user.firstName} {user.lastName}</strong>
        <div className="muted small">{user.email}{user.universityEmail && ` · ${user.universityEmail}`}</div>
        <div className="muted small">
          {user.group ? `${user.group.fullName} · ` : ""}Inscrit le {formatDate(user.createdAt)}
          {user.lastLoginAt && ` · Dernière connexion ${formatDateTime(user.lastLoginAt)}`}
        </div>
        <div className="badges" style={{ marginTop: ".4rem" }}>
          <span className="badge badge-primary">{roleLabels[user.role]}</span>
          <span className={`badge ${user.status === "Active" ? "" : user.status === "Suspended" ? "badge-danger" : "badge-warning"}`}>
            {statusLabels[user.status]}
          </span>
          {isStudent && (user.isVerified ? (
            <span className="badge badge-success">
              Vérifié{user.verificationMethod ? ` (${verificationLabels[user.verificationMethod]})` : ""}
            </span>
          ) : (
            <span className="badge badge-warning">Non vérifié</span>
          ))}
          {user.mustReselectGroup && <span className="badge badge-warning">Classe à rechoisir</span>}
        </div>
        {notice && <div style={{ marginTop: ".5rem" }}><Alert kind="success">{notice}</Alert></div>}
        {action.error && <div style={{ marginTop: ".5rem" }}><ErrorAlert error={action.error} /></div>}
      </div>
      <div className="actions">
        {isStudent && !user.isVerified && user.status === "Active" && (
          <Button size="small" loading={busy("verify")} onClick={() => run("verify")}>Valider</Button>
        )}
        {user.role === "Etudiant" && (
          <Button size="small" variant="secondary" loading={busy("promote")} onClick={() => run("promote")}>Nommer délégué</Button>
        )}
        {user.role === "Delegue" && (
          <Button size="small" variant="secondary" loading={busy("demote")} onClick={() => run("demote")}>Retirer délégué</Button>
        )}
        {user.status === "PendingInvitation" && (
          <Button size="small" variant="secondary" loading={busy("invite")} onClick={() => run("invite")}>Renvoyer l'invitation</Button>
        )}
        {user.status === "Active" && user.id !== me.id && (
          <Button size="small" variant="danger" loading={busy("suspend")}
            onClick={() => run("suspend", `Suspendre le compte de ${user.firstName} ${user.lastName} ? Ses sessions seront fermées.`)}>
            Suspendre
          </Button>
        )}
        {user.status === "Suspended" && (
          <Button size="small" variant="secondary" loading={busy("reactivate")} onClick={() => run("reactivate")}>Réactiver</Button>
        )}
      </div>
    </li>
  );
}
