// Récupère le document OpenAPI du backend en cours d'exécution (docker compose ou dotnet run),
// puis `npm run api:generate` régénère src/api/schema.d.ts.
//   npm run api:pull                      (API sur http://localhost:8080)
//   API_URL=http://localhost:5080 npm run api:pull
import { writeFile } from "node:fs/promises";

const apiUrl = process.env.API_URL ?? "http://localhost:8080";
const response = await fetch(`${apiUrl}/openapi/v1.json`);
if (!response.ok) {
  console.error(`OpenAPI introuvable sur ${apiUrl}/openapi/v1.json (HTTP ${response.status}).`);
  process.exit(1);
}
await writeFile(new URL("../openapi/v1.json", import.meta.url), JSON.stringify(await response.json(), null, 2) + "\n");
console.log(`openapi/v1.json mis à jour depuis ${apiUrl}.`);
