import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState, type PointerEvent } from "react";
import { api, call } from "../api/client";
import { toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Modal } from "../components/Modal";
import { Button, ErrorAlert } from "../components/ui";
import { uploadPicture, type ProfileView } from "./network";

/** Modifier le profil : bio (300), compétences (15), liens https. */
export function ProfileEditor({ profile, onClose }: { profile: ProfileView; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [bio, setBio] = useState(profile.bio ?? "");
  const [tags, setTags] = useState<string[]>(profile.tags);
  const [tag, setTag] = useState("");
  const [linkedIn, setLinkedIn] = useState(profile.linkedIn ?? "");
  const [gitHub, setGitHub] = useState(profile.gitHub ?? "");
  const [website, setWebsite] = useState(profile.website ?? "");
  const save = useMutation({
    mutationFn: () => call(api.PUT("/api/me/profile", { body: { bio, tags, linkedIn, gitHub, website } })),
    onSuccess: (p) => {
      queryClient.setQueryData(["network", "me"], p);
      void queryClient.invalidateQueries({ queryKey: ["network", "profile"] });
      toast("Profil enregistré.");
      onClose();
    },
  });
  const addTag = () => {
    const t = tag.trim().replace(/\s+/g, " ");
    if (t && tags.length < 15 && !tags.some((x) => x.toLowerCase() === t.toLowerCase())) setTags([...tags, t.slice(0, 30)]);
    setTag("");
  };
  return (
    <Modal title="Modifier le profil" onClose={onClose}
      footer={<><Button variant="secondary" onClick={onClose}>Annuler</Button><Button loading={save.isPending} onClick={() => save.mutate()}>Enregistrer</Button></>}>
      <div className="form net-form">
        <label className="field">
          <span>Bio</span>
          <textarea rows={4} maxLength={300} value={bio} onChange={(e) => setBio(e.target.value)} placeholder="Quelques mots sur toi, tes projets, ce que tu cherches…" />
          <span className="hint">{bio.length} / 300</span>
        </label>
        <div className="field">
          <span id="tags-label">Compétences et centres d'intérêt</span>
          <div className="net-tags-edit" aria-labelledby="tags-label">
            {tags.map((t) => (
              <span key={t} className="net-tag">{t}
                <button type="button" aria-label={`Retirer ${t}`} onClick={() => setTags(tags.filter((x) => x !== t))}><Icon name="x" size={12} /></button>
              </span>
            ))}
            {tags.length < 15 && (
              <input value={tag} maxLength={30} placeholder={tags.length === 0 ? "Python, robotique, photo… (Entrée pour ajouter)" : "Ajouter…"}
                onChange={(e) => setTag(e.target.value)} onBlur={addTag}
                onKeyDown={(e) => { if (e.key === "Enter" || e.key === ",") { e.preventDefault(); addTag(); } if (e.key === "Backspace" && !tag && tags.length) setTags(tags.slice(0, -1)); }} />
            )}
          </div>
          <span className="hint">{tags.length} / 15</span>
        </div>
        <label className="field"><span>LinkedIn</span><input type="url" inputMode="url" value={linkedIn} onChange={(e) => setLinkedIn(e.target.value)} placeholder="https://www.linkedin.com/in/…" /></label>
        <label className="field"><span>GitHub</span><input type="url" inputMode="url" value={gitHub} onChange={(e) => setGitHub(e.target.value)} placeholder="https://github.com/…" /></label>
        <label className="field"><span>Portfolio</span><input type="url" inputMode="url" value={website} onChange={(e) => setWebsite(e.target.value)} placeholder="https://…" />
          <span className="hint">Adresses https uniquement.</span></label>
        <ErrorAlert error={save.error} />
      </div>
    </Modal>
  );
}

/**
 * Recadrage dans le navigateur : déplacer (glisser) et zoomer. Photo carrée, bannière 3:1. L'image recadrée
 * est envoyée en JPEG ; le serveur la recompresse (WebP), retire les métadonnées et produit les tailles.
 */
export function PictureEditor({ kind, file, onClose }: { kind: "avatar" | "banner"; file: File; onClose: () => void }) {
  const queryClient = useQueryClient();
  const aspect = kind === "avatar" ? 1 : 3;
  const [out] = useState(kind === "avatar" ? { w: 800, h: 800 } : { w: 1500, h: 500 });
  const box = useRef<HTMLDivElement>(null);
  const [img, setImg] = useState<HTMLImageElement | null>(null);
  const [src, setSrc] = useState<string | null>(null);
  const [width, setWidth] = useState(0);
  const [zoom, setZoom] = useState(1);
  const [offset, setOffset] = useState({ x: 0, y: 0 });
  const drag = useRef<{ x: number; y: number; ox: number; oy: number } | null>(null);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    const url = URL.createObjectURL(file);
    const image = new Image();
    image.onload = () => { setImg(image); setSrc(url); };
    image.onerror = () => setError(new Error("Image illisible : choisis un fichier JPG ou PNG."));
    image.src = url;
    return () => URL.revokeObjectURL(url);
  }, [file]);
  useEffect(() => {
    const el = box.current;
    if (!el) return;
    const ro = new ResizeObserver(() => setWidth(el.clientWidth));
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  const height = width / aspect;
  const base = img && width ? Math.max(width / img.naturalWidth, height / img.naturalHeight) : 1;
  const scale = base * zoom;
  const w = (img?.naturalWidth ?? 0) * scale;
  const h = (img?.naturalHeight ?? 0) * scale;
  const clamp = (o: { x: number; y: number }) => ({
    x: Math.max(-(w - width) / 2, Math.min((w - width) / 2, o.x)),
    y: Math.max(-(h - height) / 2, Math.min((h - height) / 2, o.y)),
  });
  const pos = clamp(offset);

  const save = useMutation({
    mutationFn: async () => {
      if (!img) throw new Error("Image en cours de chargement.");
      const canvas = document.createElement("canvas");
      canvas.width = out.w;
      canvas.height = out.h;
      const ctx = canvas.getContext("2d")!;
      const ratio = out.w / width;
      ctx.fillStyle = "#fff";
      ctx.fillRect(0, 0, out.w, out.h);
      ctx.imageSmoothingQuality = "high";
      ctx.drawImage(img, ((width - w) / 2 + pos.x) * ratio, ((height - h) / 2 + pos.y) * ratio, w * ratio, h * ratio);
      const blob = await new Promise<Blob>((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error("Recadrage impossible."))), "image/jpeg", 0.9));
      return uploadPicture(kind, blob);
    },
    onSuccess: (p) => {
      queryClient.setQueryData(["network", "me"], p);
      void queryClient.invalidateQueries({ queryKey: ["network"] });
      toast(kind === "avatar" ? "Photo mise à jour." : "Bannière mise à jour.");
      onClose();
    },
  });

  const onDown = (e: PointerEvent) => { (e.target as HTMLElement).setPointerCapture(e.pointerId); drag.current = { x: e.clientX, y: e.clientY, ox: pos.x, oy: pos.y }; };
  const onMove = (e: PointerEvent) => { const d = drag.current; if (d) setOffset(clamp({ x: d.ox + e.clientX - d.x, y: d.oy + e.clientY - d.y })); };

  return (
    <Modal title={kind === "avatar" ? "Recadrer la photo" : "Recadrer la bannière"} onClose={onClose}
      footer={<><Button variant="secondary" onClick={onClose}>Annuler</Button><Button disabled={!img} loading={save.isPending} onClick={() => save.mutate()}>Enregistrer</Button></>}>
      <div className="net-crop">
        <div ref={box} className={`net-crop-box${kind === "avatar" ? " is-round" : ""}`} style={{ height: height || undefined, aspectRatio: `${aspect}` }}
          onPointerDown={onDown} onPointerMove={onMove} onPointerUp={() => { drag.current = null; }}
          onWheel={(e) => setZoom((z) => Math.min(4, Math.max(1, z - e.deltaY * 0.001)))}>
          {src && <img src={src} alt="" draggable={false} style={{ width: w, height: h, transform: `translate(calc(-50% + ${pos.x}px), calc(-50% + ${pos.y}px))` }} />}
        </div>
        <label className="net-crop-zoom">
          <Icon name="search" size={16} /><span className="sr-only">Zoom</span>
          <input type="range" min={1} max={4} step={0.01} value={zoom} onChange={(e) => setZoom(Number(e.target.value))} />
        </label>
        <p className="muted small">Glisse l'image pour la placer. {kind === "avatar" ? "La photo s'affiche en rond." : "Format large, visible en haut de ton profil."}</p>
        <ErrorAlert error={error ?? save.error} />
      </div>
    </Modal>
  );
}
