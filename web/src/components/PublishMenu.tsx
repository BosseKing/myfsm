import { useQuery, useQueryClient } from "@tanstack/react-query";
import { lazy, Suspense, useState } from "react";
import { useNavigate } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { isStudent, useCurrentUser } from "../auth/session";
import { communityPath } from "../communities/communities";
import { toast } from "./Feedback";
import { Icon, type IconName } from "./Icon";
import { Modal } from "./Modal";

type Community = Schemas["CommunitySummary"];

// Chargée à la demande : l'en-tête ne charge pas tout le réseau.
const PostEditor = lazy(() => import("../network/posts").then((m) => ({ default: m.PostEditor })));
const CommunityPublishModal = lazy(() => import("../communities/components").then((m) => ({ default: m.CommunityPublishModal })));

/** Publier dans un club (équipe : rédacteur, admin, responsable) ou un groupe (membre confirmé). Le serveur vérifie toujours. */
const canPublishIn = (c: Community) =>
  c.status === "Actif" && (c.kind === "Club" ? c.myRole !== "Aucun" : c.myMembership === "Confirme");

/**
 * Bouton « Publier » unique de l'en-tête : choisir où publier (réseau, annonce, club ou groupe, ressource). Seules
 * les destinations permises au compte sont proposées ; chaque formulaire permet de joindre une ressource existante.
 */
export function PublishButton() {
  const [open, setOpen] = useState(false);
  return (
    <>
      <button type="button" className="btn btn-small publish-btn" onClick={() => setOpen(true)} aria-label="Publier">
        <Icon name="plus" size={18} /> <span className="publish-label">Publier</span>
      </button>
      {open && <PublishChooser onClose={() => setOpen(false)} />}
    </>
  );
}

function PublishChooser({ onClose }: { onClose: () => void }) {
  const user = useCurrentUser();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [network, setNetwork] = useState(false);
  const [place, setPlace] = useState<Community | null>(null);
  const verified = !isStudent(user) || user.isVerified;
  const options = useQuery({ queryKey: ["announcements", "options"], queryFn: () => call(api.GET("/api/announcements/options")), enabled: verified });
  const clubs = useQuery({ queryKey: ["communities", "clubs", "mine"], queryFn: () => call(api.GET("/api/communities/clubs/mine")), enabled: verified });
  const groups = useQuery({ queryKey: ["communities", "groups", "mine"], queryFn: () => call(api.GET("/api/communities/groups/mine")), enabled: verified });
  const places = [...(clubs.data ?? []), ...(groups.data ?? [])].filter(canPublishIn);
  const go = (path: string) => { onClose(); navigate(path); };

  if (network) {
    return <Suspense fallback={null}><PostEditor onClose={onClose} onSaved={() => {
      onClose();
      toast("Publication en ligne.");
      void queryClient.invalidateQueries({ queryKey: ["feed"] });
      void queryClient.invalidateQueries({ queryKey: ["network", "posts"] });
    }} /></Suspense>;
  }

  // Club ou groupe : le formulaire s'ouvre directement dans la fenêtre.
  if (place) {
    return <Suspense fallback={null}><CommunityPublishModal kind={place.kind === "Club" ? "Club" : "Groupe"} slug={place.slug} name={place.name} onClose={onClose}
      onPublished={() => {
        onClose();
        toast("Publication en ligne.");
        void queryClient.invalidateQueries({ queryKey: ["feed"] });
        void queryClient.invalidateQueries({ queryKey: ["communities"] });
        navigate(communityPath(place));
      }} /></Suspense>;
  }

  return (
    <Modal title="Publier" onClose={onClose}>
      {!verified ? <p className="muted">Vérifie ton adresse universitaire pour publier.</p> : (
        <ul className="publish-list">
          <Choice icon="group" title="Publication sur le réseau" text="Pour tes connexions ou toute la FSM" onClick={() => setNetwork(true)} />
          {options.data?.canPublish && (
            <Choice icon="feed" title="Annonce" text={user.role === "Delegue" ? "Pour ta classe, ton TD, ta section ou ton niveau" : "Pour une filière, un niveau ou toute la fac"}
              onClick={() => go("/annonces/nouvelle")} />
          )}
          {places.map((c) => (
            <Choice key={c.id} icon={c.kind === "Club" ? "sparkles" : "users"} title={c.name} text={c.kind === "Club" ? "Publication du club" : "Publication du groupe"}
              onClick={() => setPlace(c)} />
          ))}
          <Choice icon="book" title="Ressource" text="Cours, TD, examen corrigé, partagé avec ta promo" onClick={() => go("/ressources/deposer")} />
        </ul>
      )}
      <p className="muted small">Dans chaque formulaire, tu peux joindre une ressource déjà déposée (un lien, sans copie du fichier).</p>
    </Modal>
  );
}

function Choice({ icon, title, text, onClick }: { icon: IconName; title: string; text: string; onClick: () => void }) {
  return (
    <li>
      <button type="button" className="publish-choice" onClick={onClick}>
        <span className="publish-icon" aria-hidden><Icon name={icon} size={20} /></span>
        <span className="publish-text"><strong>{title}</strong><span className="muted small">{text}</span></span>
        <Icon name="chevronRight" size={18} />
      </button>
    </li>
  );
}
