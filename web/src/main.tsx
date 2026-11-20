import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { ApiError } from "./api/errors";
import { refreshSession } from "./api/client";
import { App } from "./App";
import "@fontsource-variable/inter/wght.css";
import "@fontsource-variable/bricolage-grotesque/index.css";
import "./styles.css";
import "./theme";
import "./pwa";

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: true,
      // Pas de nouvel essai sur une erreur « métier » (4xx) : seulement réseau / 5xx.
      retry: (count, error) => count < 2 && !(error instanceof ApiError && error.status >= 400 && error.status < 500),
    },
  },
});

// Au démarrage, la session est recréée à partir du cookie de refresh (s'il existe).
void refreshSession();

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <App />
    </QueryClientProvider>
  </StrictMode>,
);
