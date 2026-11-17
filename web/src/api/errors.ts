/** Erreur renvoyée par l'API (format Problem Details, champ `code` stable). */
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly code: string | null,
    readonly fieldErrors: Record<string, string[]>,
    readonly extensions: Record<string, unknown>,
  ) {
    super(message);
  }

  static network() {
    return new ApiError("Serveur injoignable. Vérifiez votre connexion et réessayez.", 0, "network", {}, {});
  }

  static fromResponse(status: number, body: unknown): ApiError {
    const problem = (typeof body === "object" && body !== null ? body : {}) as Record<string, unknown>;
    const code = typeof problem.code === "string" ? problem.code : null;
    const fieldErrors = (problem.errors ?? {}) as Record<string, string[]>;
    const detail = typeof problem.detail === "string" ? problem.detail : null;
    return new ApiError(detail ?? fallbackMessage(status, code), status, code, fieldErrors, problem);
  }

  /** Messages de validation, à plat (ex : « Le mot de passe doit contenir au moins 8 caractères. »). */
  get validationMessages(): string[] {
    return Object.values(this.fieldErrors).flat();
  }
}

function fallbackMessage(status: number, code: string | null): string {
  if (code === "validation_failed") return "Certains champs sont invalides.";
  if (code === "rate_limited") return "Trop de requêtes. Réessayez dans quelques instants.";
  switch (status) {
    case 401:
      return "Votre session a expiré. Reconnectez-vous.";
    case 403:
      return "Vous n'avez pas accès à cette action.";
    case 404:
      return "Élément introuvable.";
    case 429:
      return "Trop de tentatives. Réessayez plus tard.";
    default:
      return status >= 500 ? "Erreur du serveur. Réessayez plus tard." : "La requête a échoué.";
  }
}

export function errorMessages(error: unknown): string[] {
  if (error instanceof ApiError) {
    const details = error.validationMessages;
    return details.length > 0 ? details : [error.message];
  }
  return [error instanceof Error ? error.message : "Erreur inattendue."];
}
