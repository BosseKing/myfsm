// Tests du Markdown limité des annonces : node --experimental-strip-types --test tests/
import { test } from "node:test";
import assert from "node:assert/strict";
import { parseBlocks, parseInline, plainText, safeHref } from "../src/announcements/markdown.ts";

test("gras, liens et adresses nues", () => {
  assert.deepEqual(parseInline("**Salle 101** demain"), [
    { kind: "bold", children: [{ kind: "text", text: "Salle 101" }] },
    { kind: "text", text: " demain" },
  ]);
  assert.deepEqual(parseInline("Voir [le plan](https://fsm.rnu.tn/plan)."), [
    { kind: "text", text: "Voir " },
    { kind: "link", href: "https://fsm.rnu.tn/plan", text: "le plan" },
    { kind: "text", text: "." },
  ]);
  assert.deepEqual(parseInline("Site : https://fsm.rnu.tn."), [
    { kind: "text", text: "Site : " },
    { kind: "link", href: "https://fsm.rnu.tn/", text: "https://fsm.rnu.tn" },
    { kind: "text", text: "." },
  ]);
});

test("refuse les liens dangereux et ignore le HTML", () => {
  assert.deepEqual(parseInline("[clique](javascript:alert(1))"), [{ kind: "text", text: "[clique](javascript:alert(1))" }]);
  assert.equal(safeHref("javascript:alert(1)"), null);
  assert.equal(safeHref("data:text/html,<script>"), null);
  assert.deepEqual(parseInline("<img src=x onerror=alert(1)>"), [{ kind: "text", text: "<img src=x onerror=alert(1)>" }]);
});

test("paragraphes et listes", () => {
  const blocks = parseBlocks("Bonjour,\nsuite\n\n- un\n- deux\n1. premier\n2. second\nFin");
  assert.deepEqual(blocks.map((b) => b.kind === "list" ? `${b.ordered ? "ol" : "ul"}:${b.items.length}` : `p:${b.lines.length}`),
    ["p:2", "ul:2", "ol:2", "p:1"]);
  assert.equal(plainText("**Examen** reporté\n- [Salle](https://x.tn) 101"), "Examen reporté Salle 101");
});
