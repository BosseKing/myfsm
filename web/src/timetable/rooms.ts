import { useQuery } from "@tanstack/react-query";
import { createContext, useContext } from "react";
import { api, call, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";

export type RoomDto = Schemas["RoomDto"];
export type FreeRoom = Schemas["FreeRoomDto"];
export type FavoriteRoom = Schemas["FavoriteRoomDto"];
export type RoomsNow = Schemas["RoomsNowResponse"];
export type RoomDetail = Schemas["RoomDetailResponse"];
export type RoomType = Schemas["RoomType"];
export type RoomDayStatus = Schemas["RoomDayStatus"];
export type AdminRoom = Schemas["AdminRoomDto"];
export type Closure = Schemas["ClosureDto"];

/** Même clé que le serveur : nom en minuscules, sans accents, séparateurs remplacés par « - ». */
export function roomKey(name: string) {
  return name.normalize("NFD").replace(/\p{Mn}/gu, "").toLowerCase().replace(/[^\p{L}\p{N}]+/gu, "-").replace(/^-+|-+$/g, "").slice(0, 80);
}

export const roomPath = (nameOrKey: string, isKey = false) => `/emploi-du-temps/salles/${isKey ? nameOrKey : roomKey(nameOrKey)}`;

export const ROOM_TYPES: [RoomType, string][] = [["Salle", "Salle"], ["Amphi", "Amphi"], ["Labo", "Labo"]];
export const roomTypeLabel = (t: RoomType) => ROOM_TYPES.find(([k]) => k === t)?.[1] ?? t;

export const floorLabel = (floor: number | null | undefined) =>
  floor == null ? null : floor === 0 ? "rez-de-chaussée" : floor === 1 ? "1er étage" : `${floor}e étage`;

/** « Bâtiment principal · Salle · 2e étage · 40 places » */
export function roomMeta(r: RoomDto) {
  return [r.building, roomTypeLabel(r.type), floorLabel(r.floor), r.capacity ? `${r.capacity} places` : null].filter(Boolean).join(" · ");
}

/**
 * Les salles libres sont-elles activées (feature flag) ? 404 feature_disabled : non. Le résultat sert aussi
 * à afficher l'onglet « Salles » et les liens depuis l'emploi du temps.
 */
export function useRoomFilters() {
  return useQuery({
    queryKey: ["rooms", "filters"],
    queryFn: () => call(api.GET("/api/rooms/filters")),
    staleTime: 10 * 60_000,
    retry: (count, error) => count < 1 && !(error instanceof ApiError && error.status === 404),
  });
}

export function useRoomsEnabled() {
  const filters = useRoomFilters();
  return filters.isSuccess;
}

/** Contexte : l'emploi du temps affiche les salles en liens vers leur page (flag activé). */
export const RoomLinksContext = createContext(false);
export const useRoomLinks = () => useContext(RoomLinksContext);

/** Messages pour les journées sans liste de salles (jamais de faux « libre »). */
export function statusMessage(status: RoomDayStatus, firstStart?: string | null, closure?: string | null): { title: string; text: string } | null {
  switch (status) {
    case "BeforeHours": return { title: "Les cours n'ont pas encore commencé", text: firstStart ? `Premier créneau à ${firstStart}. Utilise « Chercher un créneau » pour préparer ta journée.` : "Utilise « Chercher un créneau » pour préparer ta journée." };
    case "AfterHours": return { title: "Les cours sont terminés pour aujourd'hui", text: "Utilise « Chercher un créneau » pour demain." };
    case "NoClassDay": return { title: "Pas de cours aujourd'hui", text: "Le dimanche, l'emploi du temps ne prévoit aucun cours : les salles ne sont pas listées." };
    case "OutOfPeriod": return { title: "Hors période de l'emploi du temps", text: "Examens ou vacances : aucun cours publié pour cette date, donc aucune salle n'est annoncée libre." };
    case "Closed": return { title: closure ?? "Jour sans cours", text: "L'administration a indiqué qu'il n'y a pas cours ce jour-là." };
    case "NotSynced": return { title: "Emploi du temps pas encore disponible", text: "Il sera récupéré lors de la prochaine synchronisation." };
    default: return null;
  }
}
