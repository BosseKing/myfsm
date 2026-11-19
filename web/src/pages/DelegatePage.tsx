import { useState } from "react";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { useCurrentUser } from "../auth/session";
import { Button, ErrorAlert, PageHeader } from "../components/ui";
import { formatDate, roleLabels, verificationLabels } from "../format";
import { EmptyState, SkeletonRows } from "../components/Feedback";

type Filter = "all" | "unverified";

export function DelegatePage() {
  const user = useCurrentUser();
  const queryClient = useQueryClient();
  const [filter, setFilter] = useState<Filter>("unverified");

  const students = useQuery({
    queryKey: ["delegate", "students", filter],
    queryFn: () =>
      call(api.GET("/api/delegate/students", { params: { query: filter === "unverified" ? { verified: false } : {} } })),
    placeholderData: keepPreviousData,
  });

  const verify = useMutation({
    mutationFn: (studentId: string) =>
      call(api.POST("/api/delegate/students/{studentId}/verify", { params: { path: { studentId } } })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["delegate"] }),
  });

  return (
    <main className="page">
      <PageHeader title="Ma classe">
        Étudiants de <strong>{user.group?.fullName}</strong>. Validez ceux que vous connaissez : leur compte sera vérifié.
      </PageHeader>

      <div className="tabs" role="group" aria-label="Filtre">
        <button type="button" aria-pressed={filter === "unverified"} onClick={() => setFilter("unverified")}>À valider</button>
        <button type="button" aria-pressed={filter === "all"} onClick={() => setFilter("all")}>Tous</button>
      </div>

      <ErrorAlert error={verify.error} />
      {students.isPending ? (
        <SkeletonRows count={3} />
      ) : students.isError ? (
        <ErrorAlert error={students.error} />
      ) : students.data.length === 0 ? (
        <EmptyState icon={filter === "unverified" ? "check" : "users"} title={filter === "unverified" ? "Tout le monde est validé" : "Personne d'autre pour l'instant"}>
          {filter === "unverified" ? "Aucun étudiant de ta classe n'attend de validation." : "Aucun autre étudiant n'est inscrit dans ta classe."}
        </EmptyState>
      ) : (
        <ul className="list">
          {students.data.map((s) => (
            <li key={s.id} className="list-item">
              <div className="grow">
                <strong>{s.firstName} {s.lastName}</strong>
                <span className="muted small">Inscrit le {formatDate(s.createdAt)}</span>
              </div>
              <div className="badges">
                {s.role === "Delegue" && <span className="badge badge-primary">{roleLabels.Delegue}</span>}
                {s.isVerified ? (
                  <span className="badge badge-success">
                    Vérifié{s.verificationMethod ? ` (${verificationLabels[s.verificationMethod]})` : ""}
                  </span>
                ) : (
                  <span className="badge badge-warning">Non vérifié</span>
                )}
              </div>
              {!s.isVerified && (
                <Button size="small" loading={verify.isPending && verify.variables === s.id}
                  onClick={() => verify.mutate(s.id)}>
                  Valider
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
    </main>
  );
}
