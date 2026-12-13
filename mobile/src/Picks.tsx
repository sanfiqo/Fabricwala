import React, { useState, useEffect, useRef, useContext } from "react";
import { View, ScrollView } from "react-native";
import Storage from "@react-native-async-storage/async-storage";
import { T, Btn, Tap, Title, c, row } from "./ui";
import { api, ProductDetail, SupplierProfile, Page } from "./api";
import { Load, useAction } from "./data";
import type { Nav, Route } from "./Market";

type Ref = { slug: string; title: string };
type Picks = {
  viewed: Ref[];
  compare: Ref[];
  suppliers: SupplierProfile[];
  terms: { scope: string; q: string }[];
};
const empty: Picks = { viewed: [], compare: [], suppliers: [], terms: [] };
type Change = (fn: (before: Picks) => Picks) => void;
const Context = React.createContext<{ data: Picks; change: Change }>({
  data: empty,
  change: () => {},
});
export const usePicks = () => useContext(Context);
export function PicksProvider({
  id,
  children,
}: {
  id: string;
  children: React.ReactNode;
}) {
  const [data, set] = useState<Picks>(),
    [error, fail] = useState(false);
  const current = useRef(empty),
    queue = useRef(Promise.resolve());
  useEffect(() => {
    let alive = true;
    Storage.getItem(id)
      .then((raw) => {
        if (alive) {
          current.current = raw ? JSON.parse(raw) : empty;
          set(current.current);
        }
      })
      .catch(() => {
        if (alive) {
          fail(true);
          set(empty);
        }
      });
    return () => {
      alive = false;
    };
  }, [id]);
  function change(fn: (before: Picks) => Picks) {
    const next = fn(current.current);
    if (next === current.current) return;
    current.current = next;
    set(next);
    queue.current = queue.current
      .then(() => Storage.setItem(id, JSON.stringify(next)))
      .catch(() => fail(true));
  }
  return (
    <Context.Provider value={{ data: data || empty, change }}>
      {error && <T>Device storage unavailable. Changes may not persist.</T>}
      {data ? children : <T>Loading workspace…</T>}
    </Context.Provider>
  );
}
export function remember(change: Change, scope: string, term: string) {
  const q = term.trim();
  if (q.length < 2) return;
  change((old) =>
    old.terms[0]?.scope === scope && old.terms[0]?.q === q
      ? old
      : {
          ...old,
          terms: [
            { scope, q },
            ...old.terms.filter(
              (t) => t.scope !== scope || t.q.toLowerCase() !== q.toLowerCase(),
            ),
          ].slice(0, 15),
        },
  );
}
type Saved = {
  productId: number;
  slug: string;
  title: string;
  sellerName: string;
  available: boolean;
};
export function Wishlist({ go }: Nav) {
  const [page, turn] = useState(1),
    [revision, bump] = useState(0);
  const { run, busy, feedback } = useAction();
  return (
    <>
      <Title>Wishlist</Title>
      {feedback}
      <Load<Page<Saved>>
        key={revision}
        url={"saved-products?pageSize=12&page=" + page}
      >
        {(d) => (
          <>
            {!d.items.length && <T>No saved fabrics on this page.</T>}
            {d.items.map((p) => (
              <View key={p.productId} style={row}>
                <Tap
                  disabled={!p.available}
                  style={{ flex: 1, alignItems: "flex-start" }}
                  on={() => go({ name: "Product", key: p.slug })}
                >
                  <T b={700}>{p.title}</T>
                  <T>{p.available ? p.sellerName : "Unavailable"}</T>
                </Tap>
                <Btn
                  quiet
                  title="Remove"
                  disabled={busy}
                  on={() =>
                    run(async () => {
                      await api(
                        "saved-products/" + p.productId,
                        undefined,
                        "DELETE",
                      );
                      if (page > 1 && d.items.length === 1) turn(page - 1);
                      bump(revision + 1);
                    })
                  }
                />
              </View>
            ))}
            {page > 1 && (
              <Btn quiet title="Previous" on={() => turn(page - 1)} />
            )}
            {page * d.pageSize < d.total && (
              <Btn quiet title="Next" on={() => turn(page + 1)} />
            )}
          </>
        )}
      </Load>
    </>
  );
}
export function stock(p: ProductDetail) {
  const variants = p.variants?.filter((v) => v.isActive !== false);
  if (!variants?.length || variants.some((v) => !Number.isFinite(v.stockQty)))
    return "Stock unconfirmed";
  const qty = variants.reduce((n, v) => n + v.stockQty, 0);
  return qty <= 0
    ? "Out of stock"
    : qty + " " + p.unit + " available" + (qty < p.moq ? " · Below MOQ" : "");
}
export function SaveSupplier({ p }: { p: SupplierProfile }) {
  const { data, change } = usePicks(),
    saved = data.suppliers.some((s) => s.id === p.id);
  return (
    <Btn
      quiet
      title={saved ? "Remove saved supplier" : "Save supplier on device"}
      on={() =>
        change((old) => ({
          ...old,
          suppliers: saved
            ? old.suppliers.filter((s) => s.id !== p.id)
            : [p, ...old.suppliers],
        }))
      }
    />
  );
}
export function CompareButton({ p }: { p: Ref }) {
  const { data, change } = usePicks(),
    selected = data.compare.some((x) => x.slug === p.slug),
    full = data.compare.length >= 4 && !selected;
  return (
    <Btn
      quiet
      title={
        selected
          ? "Remove from comparison"
          : full
            ? "Comparison full (4)"
            : "Add to comparison"
      }
      disabled={full}
      on={() =>
        change((old) => ({
          ...old,
          compare: selected
            ? old.compare.filter((x) => x.slug !== p.slug)
            : [...old.compare, { slug: p.slug, title: p.title }],
        }))
      }
    />
  );
}
export function ProductTools({ p, nav }: { p: ProductDetail; nav: Nav }) {
  const { data, change } = usePicks();
  const { run, busy, feedback } = useAction();
  const [saved, set] = useState(false);
  useEffect(
    () =>
      change((old) => ({
        ...old,
        viewed: [
          { slug: p.slug, title: p.title },
          ...old.viewed.filter((x) => x.slug !== p.slug),
        ].slice(0, 12),
      })),
    [p.slug],
  );
  return (
    <>
      <T b={700}>{stock(p)}</T>
      {p.variants
        ?.filter((v) => v.isActive !== false)
        .map((v) => (
          <T key={v.id}>
            {[v.colour, v.size].filter(Boolean).join(" / ") || v.sku} ·{" "}
            {v.stockQty} {p.unit}
          </T>
        ))}
      {p.slabs?.map((s) => (
        <T key={s.minQty}>
          {s.minQty}
          {s.maxQty ? "–" + s.maxQty : "+"} · ₹{s.pricePerUnit}/{p.unit}
        </T>
      ))}
      {!nav.seller && (
        <>
          <Btn
            title="Request sample"
            on={() =>
              nav.go({ name: "SampleForm", key: String(p.id), q: p.title })
            }
          />
          {feedback}
          <Btn
            quiet
            disabled={busy}
            title={saved ? "Open wishlist" : "Save to wishlist"}
            on={() =>
              saved
                ? nav.go({ name: "Wishlist" })
                : run(async () => {
                    await api("saved-products/" + p.id, undefined, "PUT");
                    set(true);
                  })
            }
          />
        </>
      )}
      <CompareButton p={p} />
      {!!data.compare.length && (
        <Btn
          quiet
          title={"Compare (" + data.compare.length + ")"}
          on={() => nav.go({ name: "Compare" })}
        />
      )}
    </>
  );
}
const comparisonRows: [string, (p: ProductDetail) => string][] = [
  ["Starting price", (p) => "₹" + p.priceFrom + " / " + p.unit],
  ["MOQ", (p) => p.moq + " " + p.unit],
  ["Stock", stock],
  ["Material", (p) => p.material],
  ["Specification", (p) => p.fabricSpec],
  ["Dispatch", (p) => p.dispatchDays + " days"],
  ["Supplier", (p) => p.sellerName],
  ["City", (p) => p.sellerCity],
];
function Comparison({ items, go }: { items: Ref[]; go: Nav["go"] }) {
  const [details, set] = useState<Record<string, ProductDetail | null>>({}),
    [revision, retry] = useState(0);
  useEffect(() => {
    let live = true;
    set({});
    Promise.all(
      items.map(async (item) => {
        const p = await api<ProductDetail>(
          "products/" + encodeURIComponent(item.slug),
        ).catch(() => null);
        return [item.slug, p] as const;
      }),
    ).then((pairs) => {
      if (live) set(Object.fromEntries(pairs));
    });
    return () => {
      live = false;
    };
  }, [items, revision]);
  if (!items.length) return <T>Open a product and tap Add to comparison.</T>;
  if (!Object.keys(details).length)
    return <T>Checking current prices and stock…</T>;
  return (
    <>
      {items.some((p) => !details[p.slug]) && (
        <Btn
          quiet
          title="Retry unavailable products"
          on={() => retry(revision + 1)}
        />
      )}
      <ScrollView horizontal>
        <View>
          <View style={{ ...row, alignItems: "stretch" }}>
            {items.map((p) => (
              <View
                key={p.slug}
                style={{
                  width: 158,
                  gap: 8,
                  padding: 6,
                  justifyContent: "space-between",
                }}
              >
                <Tap on={() => go({ name: "Product", key: p.slug })}>
                  <T b={800}>{details[p.slug]?.title || p.title} ↗</T>
                </Tap>
                <CompareButton p={p} />
              </View>
            ))}
          </View>
          {comparisonRows.map(([label, read]) => (
            <View
              key={label}
              style={{
                ...row,
                alignItems: "stretch",
                borderBottomWidth: 1,
                borderColor: c.line,
              }}
            >
              {items.map((p) => {
                const detail = details[p.slug];
                return (
                  <View
                    key={p.slug}
                    style={{ width: 158, padding: 10, gap: 4 }}
                  >
                    <T size={12} style={{ color: c.sub }}>
                      {label}
                    </T>
                    <T b={700}>
                      {detail ? read(detail) || "—" : "Unavailable"}
                    </T>
                  </View>
                );
              })}
            </View>
          ))}
        </View>
      </ScrollView>
    </>
  );
}
export function PicksPage({ nav, route }: { nav: Nav; route: Route }) {
  const { data, change } = usePicks(),
    { go, seller, rfq } = nav;
  if (route.name === "Compare")
    return (
      <>
        <Title>Compare fabrics</Title>
        <T>
          Compare up to four. Prices are starting rates. Check units and
          quantity tiers.
        </T>
        {data.compare.length < 4 && (
          <Btn
            quiet
            title="Browse fabrics"
            on={() => go({ name: "Fabrics" })}
          />
        )}
        <Comparison items={data.compare} go={go} />
      </>
    );
  return (
    <>
      <Title>Sourcing tools</Title>
      {seller && <StockAlerts />}
      <Btn title="Sample requests" on={() => go({ name: "Samples" })} />
      {!seller && (
        <Btn quiet title="Wishlist" on={() => go({ name: "Wishlist" })} />
      )}
      {rfq && (
        <Btn
          quiet
          title={seller ? "Match buyer requests" : "Match suppliers"}
          on={() => go({ name: "Matches" })}
        />
      )}
      <Btn
        quiet
        title={"Compare (" + data.compare.length + "/4)"}
        on={() => go({ name: "Compare" })}
      />
      <T b={800} size={18}>
        Saved suppliers · This device
      </T>
      {!data.suppliers.length && <T>Save suppliers from their profiles.</T>}
      {data.suppliers.map((p) => (
        <View key={p.id} style={row}>
          <Tap
            style={{ flex: 1 }}
            on={() => go({ name: "Supplier", key: String(p.id) })}
          >
            <T b={700}>{p.displayName}</T>
          </Tap>
          <Tap
            on={() =>
              change((o) => ({
                ...o,
                suppliers: o.suppliers.filter((x) => x.id !== p.id),
              }))
            }
          >
            <T>Remove</T>
          </Tap>
        </View>
      ))}
      <T b={800} size={18}>
        Recently viewed
      </T>
      {!data.viewed.length && <T>No fabrics viewed on this device.</T>}
      {data.viewed.map((p) => (
        <Tap
          key={p.slug}
          style={{ alignItems: "flex-start" }}
          on={() => go({ name: "Product", key: p.slug })}
        >
          <T>{p.title}</T>
        </Tap>
      ))}
      <T b={800} size={18}>
        Recent searches
      </T>
      {data.terms.map((t) => (
        <Tap
          key={t.scope + t.q}
          style={{ alignItems: "flex-start" }}
          on={() => go({ name: t.scope as Route["name"], q: t.q })}
        >
          <T>
            {t.scope} · {t.q}
          </T>
        </Tap>
      ))}
      <Btn
        quiet
        title="Clear device history"
        on={() => change((o) => ({ ...o, viewed: [], terms: [] }))}
      />
    </>
  );
}

function StockAlerts() {
  const [threshold, set] = useState<number | null>(null);
  return (
    <>
      <Btn
        quiet
        title={threshold === null ? "Check low stock" : "Close stock alerts"}
        on={() => set(threshold === null ? 5 : null)}
      />
      {threshold !== null && (
        <>
          <View style={{ ...row, flexWrap: "wrap" }}>
            {[0, 5, 20].map((n) => (
              <Tap
                key={n}
                selected={threshold === n}
                style={{
                  backgroundColor: threshold === n ? c.tint : c.quiet,
                  paddingHorizontal: 10,
                }}
                on={() => set(n)}
              >
                <T>{n ? "Up to " + n : "Out of stock"}</T>
              </Tap>
            ))}
          </View>
          <Load<{ alerts: { id: number; sku: string; stockQty: number }[] }>
            url={"seller/inventory/alerts?threshold=" + threshold}
          >
            {(data) => (
              <>
                {data.alerts.length === 0 && (
                  <T>No stock alerts at this threshold.</T>
                )}
                {data.alerts.map((a) => (
                  <View
                    key={a.id}
                    style={{
                      ...row,
                      justifyContent: "space-between",
                      flexWrap: "wrap",
                    }}
                  >
                    <T b={700}>{a.sku}</T>
                    <T>
                      {a.stockQty === 0 ? "Out of stock" : a.stockQty + " left"}
                    </T>
                  </View>
                ))}
              </>
            )}
          </Load>
        </>
      )}
    </>
  );
}
