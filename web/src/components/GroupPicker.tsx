import { useEffect, useMemo, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { api, call, type Schemas } from "../api/client";
import { ErrorAlert, Loading, SelectField } from "./ui";

type Tree = Schemas["GroupTreeResponse"];
type Td = Schemas["GroupTreeTd"];
type Tp = Schemas["GroupTreeTp"];

export const groupTreeQuery = {
  queryKey: ["groups", "tree"] as const,
  queryFn: () => call(api.GET("/api/groups/tree")),
  staleTime: 5 * 60_000,
};

const OTHER = "__other__";

/** Ordre et libellés des groupes de la liste des filières. */
const CATEGORIES: [Schemas["ProgramCategory"], string][] = [
  ["CyclePreparatoire", "Cycle préparatoire"],
  ["Licence", "Licences"],
  ["MastereProfessionnel", "Mastères professionnels"],
  ["MastereRecherche", "Mastères de recherche"],
  ["Autre", "Autres"],
];
const tdKey = (td: Td) => `${td.td ?? ""}|${td.section ?? ""}`;

function tdLabel(td: Td): string {
  const section = td.section ? (td.section.length === 1 ? `section ${td.section}` : `parcours ${td.section}`) : null;
  if (td.td != null) return section ? `TD ${td.td} (${section})` : `TD ${td.td}`;
  return section ? section[0]!.toUpperCase() + section.slice(1) : "Classe unique";
}

const tpLabel = (tp: Tp) => (tp.tp != null ? `TP ${tp.tp}` : "Classe entière");

/** Retrouve le chemin filière → niveau → TD → TP d'une classe déjà choisie. */
function findPath(tree: Tree, groupId: string) {
  for (const p of tree.programs)
    for (const l of p.levels)
      for (const td of l.tds)
        if (td.tps.some((tp) => tp.groupId === groupId)) return { program: p.program, level: String(l.level), td: tdKey(td) };
  if (tree.unclassified.some((g) => g.groupId === groupId)) return { program: OTHER, level: "", td: "" };
  return null;
}

type Props = {
  value: string | null;
  onChange: (groupId: string | null) => void;
  /** Classe actuelle de l'étudiant : présélectionnée à l'ouverture. */
  initialGroupId?: string | null;
};

/** Choix de classe en cascade : filière → niveau → TD / section → TP. */
export function GroupPicker({ value, onChange, initialGroupId }: Props) {
  const tree = useQuery(groupTreeQuery);
  const [program, setProgram] = useState("");
  const [level, setLevel] = useState("");
  const [td, setTd] = useState("");
  const [initialised, setInitialised] = useState(false);

  useEffect(() => {
    if (!tree.data || initialised) return;
    const path = initialGroupId ? findPath(tree.data, initialGroupId) : null;
    if (path && initialGroupId) {
      setProgram(path.program);
      setLevel(path.level);
      setTd(path.td);
      onChange(initialGroupId);
    }
    setInitialised(true);
  }, [tree.data, initialGroupId, initialised, onChange]);

  const programNode = tree.data?.programs.find((p) => p.program === program);
  const levels = programNode?.levels ?? [];
  const levelNode = levels.length === 1 ? levels[0] : levels.find((l) => String(l.level) === level);
  const tds = levelNode?.tds ?? [];
  const tdNode = tds.length === 1 ? tds[0] : tds.find((t) => tdKey(t) === td);
  const tps = tdNode?.tps ?? [];

  // Une seule classe possible au dernier niveau : sélectionnée d'office.
  const resolved = useMemo(() => {
    if (program === OTHER) return tree.data?.unclassified.find((g) => g.groupId === value) ?? null;
    if (tps.length === 1) return tps[0]!;
    return tps.find((tp) => tp.groupId === value) ?? null;
  }, [program, tps, value, tree.data]);

  useEffect(() => {
    if (!initialised) return;
    const id = resolved?.groupId ?? null;
    if (id !== value) onChange(id);
  }, [resolved, value, onChange, initialised]);

  if (tree.isPending) return <Loading label="Chargement des classes…" />;
  if (tree.isError) return <ErrorAlert error={tree.error} />;

  const { programs, unclassified } = tree.data;
  if (programs.length === 0 && unclassified.length === 0) {
    return <p className="muted">Aucune classe disponible pour le moment. Réessayez plus tard.</p>;
  }

  return (
    <div className="form">
      <SelectField
        label="Filière"
        value={program}
        required
        onChange={(e) => {
          setProgram(e.target.value);
          setLevel("");
          setTd("");
          onChange(null);
        }}
      >
        <option value="" disabled>Choisir…</option>
        {CATEGORIES.map(([category, label]) => {
          const items = programs.filter((p) => p.category === category);
          if (items.length === 0) return null;
          return (
            <optgroup key={category} label={label}>
              {items.map((p) => (
                <option key={p.program} value={p.program}>
                  {p.name !== p.program ? `${p.name} (${p.program})` : p.program}
                </option>
              ))}
            </optgroup>
          );
        })}
        {unclassified.length > 0 && <option value={OTHER}>Autre classe</option>}
      </SelectField>

      {program === OTHER && (
        <SelectField label="Classe" value={value ?? ""} required onChange={(e) => onChange(e.target.value || null)}>
          <option value="" disabled>Choisir…</option>
          {unclassified.map((g) => (
            <option key={g.groupId} value={g.groupId}>{g.displayName ?? g.fullName}</option>
          ))}
        </SelectField>
      )}

      {programNode && (
        <div className="row">
          {levels.length > 1 && (
            <SelectField label="Niveau" value={level} required onChange={(e) => { setLevel(e.target.value); setTd(""); onChange(null); }}>
              <option value="" disabled>Choisir…</option>
              {levels.map((l) => (
                <option key={l.level} value={l.level}>{`${l.level}${l.level === 1 ? "re" : "e"} année`}</option>
              ))}
            </SelectField>
          )}
          {levelNode && tds.length > 1 && (
            <SelectField label="TD / section" value={td} required onChange={(e) => { setTd(e.target.value); onChange(null); }}>
              <option value="" disabled>Choisir…</option>
              {tds.map((t) => (
                <option key={tdKey(t)} value={tdKey(t)}>{tdLabel(t)}</option>
              ))}
            </SelectField>
          )}
          {tdNode && tps.length > 1 && (
            <SelectField label="TP" value={resolved?.groupId ?? ""} required onChange={(e) => onChange(e.target.value || null)}>
              <option value="" disabled>Choisir…</option>
              {tps.map((tp) => (
                <option key={tp.groupId} value={tp.groupId}>{tpLabel(tp)}</option>
              ))}
            </SelectField>
          )}
        </div>
      )}

      {resolved && (
        <div className="selected-group" aria-live="polite">
          ✓ {resolved.fullName}
          {resolved.displayName && resolved.displayName !== resolved.fullName && (
            <span className="muted small">— {resolved.displayName}</span>
          )}
        </div>
      )}
    </div>
  );
}
