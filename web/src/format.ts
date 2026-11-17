import type { Schemas } from "./api/client";

const dateTime = new Intl.DateTimeFormat("fr-FR", { dateStyle: "medium", timeStyle: "short" });
const date = new Intl.DateTimeFormat("fr-FR", { dateStyle: "long" });

export const formatDateTime = (value: string | null | undefined) => (value ? dateTime.format(new Date(value)) : "—");
export const formatDate = (value: string | null | undefined) => (value ? date.format(new Date(value)) : "—");

export const roleLabels: Record<Schemas["UserRole"], string> = {
  Etudiant: "Étudiant",
  Delegue: "Délégué",
  Enseignant: "Enseignant",
  Admin: "Admin",
};

export const statusLabels: Record<Schemas["UserStatus"], string> = {
  PendingInvitation: "Invitation en attente",
  Active: "Actif",
  Suspended: "Suspendu",
};

export const verificationLabels: Record<NonNullable<Schemas["VerificationMethod"]>, string> = {
  UniversityEmail: "adresse universitaire",
  Delegate: "délégué",
  Admin: "administrateur",
  Invitation: "invitation",
};

export const UNIVERSITY_DOMAIN = "fsm.u-monastir.tn";
