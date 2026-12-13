import React, { useState, useEffect } from "react";
import { View } from "react-native";
import { api, Page, ProductSummary, SupplierProfile } from "./api";
import { Tap, T, c, row } from "./ui";
import { usePicks } from "./Picks";
const glossary =
  "cotton linen silk denim georgette chiffon rayon polyester velvet twill jacquard jersey viscose satin embroidered organza canvas khadi poplin wool muslin crepe".split(
    " ",
  );
function distance(a: string, b: string) {
  const d = Array.from({ length: b.length + 1 }, (_, i) => i);
  for (let i = 1; i <= a.length; i++) {
    let prev = d[0];
    d[0] = i;
    for (let j = 1; j <= b.length; j++) {
      const next = d[j];
      d[j] = Math.min(
        d[j] + 1,
        d[j - 1] + 1,
        prev + (a[i - 1] === b[j - 1] ? 0 : 1),
      );
      prev = next;
    }
  }
  return d[b.length];
}
function correction(q: string, words: string[]) {
  const parts = q.split(/\s+/);
  for (let i = 0; i < parts.length; i++) {
    const token = parts[i].toLowerCase();
    if (
      token.length < 4 ||
      token.length > 30 ||
      words.some((w) => w.startsWith(token))
    )
      continue;
    const best = words
      .filter((w) => Math.abs(w.length - token.length) <= 2)
      .map((w) => ({ w, n: distance(token, w) }))
      .sort((a, b) => a.n - b.n)[0];
    if (best && best.n <= (token.length >= 5 ? 2 : 1)) {
      parts[i] = best.w;
      return parts.join(" ");
    }
  }
}
export function Suggestions({
  q,
  scope,
  choose,
  results,
}: {
  q: string;
  scope: string;
  choose: (v: string) => void;
  results?: string[];
}) {
  const { data } = usePicks(),
    term = q.trim().toLowerCase(),
    fabric = scope === "Fabrics";
  const [live, set] = useState<string[]>([]);
  useEffect(() => {
    let current = true;
    set([]);
    if (results || term.length < 2 || term.length > (fabric ? 200 : 100))
      return;
    const timer = setTimeout(() => {
      const endpoint = fabric
        ? "products"
        : scope === "Buyers"
          ? "buyers"
          : "suppliers";
      api<Page<ProductSummary | SupplierProfile>>(
        endpoint + "?page=1&pageSize=4&q=" + encodeURIComponent(term),
      )
        .then((page) => {
          if (current)
            set(
              page.items.map((x) => ("title" in x ? x.title : x.displayName)),
            );
        })
        .catch(() => {});
    }, 400);
    return () => {
      current = false;
      clearTimeout(timer);
    };
  }, [scope, term, !!results]);
  if (term.length < 2) return null;
  const options = Array.from(
    new Set([
      ...(results || live),
      ...data.terms.filter((t) => t.scope === scope).map((t) => t.q),
      ...(fabric
        ? [...glossary, ...data.viewed.map((p) => p.title)]
        : scope === "Suppliers"
          ? data.suppliers.map((s) => s.displayName)
          : []),
    ]),
  );
  const choices = options
    .filter((x) => x.toLowerCase().includes(term) && x.toLowerCase() !== term)
    .slice(0, 3);
  const fix =
    fabric && !choices.length && !results?.length
      ? correction(q.trim(), glossary)
      : undefined;
  if (!fix && !choices.length) return null;
  return (
    <View style={{ ...row, flexWrap: "wrap" }}>
      {(fix ? [fix] : choices).map((v) => (
        <Tap
          key={v}
          style={{
            paddingHorizontal: 10,
            backgroundColor: c.tint,
            maxWidth: "100%",
          }}
          on={() => choose(v)}
        >
          <T size={13} style={{ color: c.active }}>
            {fix ? "Did you mean " + v + "?" : v}
          </T>
        </Tap>
      ))}
    </View>
  );
}
