import React, { useState } from "react";
import { View } from "react-native";
import { Load } from "./data";
import { Page, ProductSummary, RfqSummary } from "./api";
import { Btn, Tap, Title, T, c } from "./ui";
import type { Nav } from "./Market";
type Listing = ProductSummary & { availableStock?: number };
type Item = Listing | RfqSummary;
type Own = {
  id: number;
  title: string;
  priceFrom?: number;
  totalStock?: number;
};
function words(s: string) {
  return new Set(
    s
      .toLowerCase()
      .split(/[^\p{L}\p{N}]+/u)
      .filter(
        (w) =>
          w.length >= 3 &&
          ![
            "the",
            "and",
            "for",
            "need",
            "fabric",
            "required",
            "metre",
            "bulk",
          ].includes(w),
      ),
  );
}
export function match(p: Listing, r: RfqSummary) {
  if (p.unit !== r.unit || p.moq > r.quantity || r.status !== "Open")
    return null;
  const tags = words(p.title + " " + (p.material || "")),
    shared = [...words(r.title)].filter((w) => tags.has(w));
  const category = !!r.categoryId && r.categoryId === p.categoryId;
  if (!category && !shared.length) return null;
  const reasons = [
    ...shared,
    ...(category ? ["same category"] : []),
    "MOQ fits",
  ];
  if (r.targetPricePerUnit != null && p.priceFrom <= r.targetPricePerUnit)
    reasons.push("starting price fits");
  if (p.availableStock != null && p.availableStock >= r.quantity)
    reasons.push("stock covers quantity");
  return reasons;
}
function Pages({
  data,
  page,
  turn,
}: {
  data: Page<unknown>;
  page: number;
  turn: (p: number) => void;
}) {
  return (
    <>
      {page > 1 && <Btn quiet title="Previous" on={() => turn(page - 1)} />}
      {page * data.pageSize < data.total && (
        <Btn quiet title="Next" on={() => turn(page + 1)} />
      )}
    </>
  );
}
export function Matches(nav: Nav) {
  const [page, turn] = useState(1),
    [selected, choose] = useState<Own>(),
    seller = nav.seller;
  return (
    <>
      <Title>{seller ? "Match buyer requests" : "Match suppliers"}</Title>
      {selected ? (
        <>
          <T b={700}>{selected.title}</T>
          <Btn quiet title="Change selection" on={() => choose(undefined)} />
          <Load<Item>
            url={(seller ? "seller/products/" : "rfqs/") + selected.id}
          >
            {(raw) => (
              <Rank
                nav={nav}
                source={
                  "summary" in raw
                    ? (raw.summary as RfqSummary)
                    : ({
                        ...raw,
                        priceFrom:
                          selected.priceFrom ?? (raw as Listing).priceFrom,
                        availableStock: selected.totalStock,
                      } as Listing)
                }
              />
            )}
          </Load>
        </>
      ) : (
        <>
          <T>
            {seller
              ? "Choose an active product to find open requests."
              : "Choose an open request to find suitable listings."}
          </T>
          <Load<Page<Own>>
            url={
              (seller ? "seller/products?filter=active" : "rfqs?status=Open") +
              "&pageSize=20&page=" +
              page
            }
          >
            {(d) => (
              <>
                {!d.items.length && (
                  <T>{seller ? "No active products." : "No open requests."}</T>
                )}
                {d.items.map((x) => (
                  <Btn quiet key={x.id} title={x.title} on={() => choose(x)} />
                ))}
                <Pages data={d} page={page} turn={turn} />
              </>
            )}
          </Load>
          {!seller && (
            <Btn title="Post a request" on={() => nav.go({ name: "New" })} />
          )}
        </>
      )}
    </>
  );
}
function Rank({ nav, source }: { nav: Nav; source: Item }) {
  const [page, turn] = useState(1);
  const url =
    ("quantity" in source
      ? "products?maxMoq=" + source.quantity + "&"
      : "seller/rfqs?") +
    "pageSize=50&page=" +
    page;
  return (
    <Load<Page<Item>> url={url}>
      {(d) => {
        const hits = d.items
          .flatMap((item) => {
            const p = "quantity" in source ? (item as Listing) : source,
              r = "quantity" in source ? source : (item as RfqSummary);
            const reasons = match(p, r);
            return reasons ? [{ p, r, reasons }] : [];
          })
          .sort((a, b) => b.reasons.length - a.reasons.length);
        return (
          <>
            <T size={13}>
              Ranked within this page of {d.items.length} candidates. Unit and
              MOQ must fit. Product title, material or category must overlap.
            </T>
            {!hits.length && <T>No matches on this page.</T>}
            {hits.map(({ p, r, reasons }) => (
              <View
                key={nav.seller ? r.id : p.id}
                style={{
                  gap: 8,
                  paddingVertical: 12,
                  borderTopWidth: 1,
                  borderColor: c.line,
                }}
              >
                <T b={700}>
                  {nav.seller ? r.title : p.sellerName + " · " + p.title}
                </T>
                <T>
                  {r.quantity} {r.unit} · {r.deliveryCity} · From ₹{p.priceFrom}
                  /{p.unit}
                </T>
                <T style={{ color: c.accent }}>{reasons.join(" · ")}</T>
                <Btn
                  title={nav.seller ? "View buyer request" : "View fabric"}
                  on={() =>
                    nav.go(
                      nav.seller
                        ? { name: "Request", key: String(r.id) }
                        : { name: "Product", key: p.slug },
                    )
                  }
                />
                {!nav.seller && (
                  <Btn
                    quiet
                    title="Supplier profile"
                    on={() =>
                      nav.go({
                        name: "Supplier",
                        key: String(p.sellerBusinessId),
                      })
                    }
                  />
                )}
              </View>
            ))}
            <Pages data={d} page={page} turn={turn} />
          </>
        );
      }}
    </Load>
  );
}
