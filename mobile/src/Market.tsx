import React, { useState } from "react";
import {
  ScrollView,
  View,
  Image,
  useWindowDimensions,
  TextInput,
} from "react-native";
import {
  Bell,
  FilePenLine,
  ClipboardList,
  ArrowRight,
  UsersRound,
  SlidersHorizontal,
  ArrowUpRight,
  Search,
  ChevronRight,
} from "lucide-react-native";
import { T, Title, Mark, Tap, Btn, c, row } from "./ui";
import { Load } from "./data";
import {
  origin,
  Page,
  ProductSummary,
  ProductDetail,
  SupplierProfile,
} from "./api";
export type Route = {
  name:
    | "Alerts"
    | "Buyers"
    | "Buyer"
    | "Home"
    | "Fabrics"
    | "Suppliers"
    | "Account"
    | "Requests"
    | "New"
    | "Drafts"
    | "Quotes"
    | "Request"
    | "Product"
    | "Supplier";
  key?: string;
  q?: string;
};
export type Nav = { go: (route: Route) => void; seller: boolean; rfq: boolean };
export const money = (n: number) =>
  "₹" + n.toLocaleString("en-IN", { maximumFractionDigits: 2 });
export function SearchBar({
  initial = "",
  on,
  hint,
  filter,
  active,
}: {
  initial?: string;
  on: (q: string) => void;
  hint: string;
  filter?: () => void;
  active?: boolean;
}) {
  const [q, set] = useState(initial),
    [focused, focus] = useState(false);
  const submit = () => on(q.trim());
  return (
    <View
      style={{
        ...row,
        backgroundColor: c.quiet,
        gap: 0,
        borderRadius: 16,
        paddingLeft: 4,
        paddingRight: 4,
        minHeight: 50,
        borderWidth: 1,
        borderColor: focused ? c.accent : c.line,
      }}
    >
      <Tap label="Search" on={submit} style={{ borderRadius: 30 }}>
        <Search color={c.ink} size={21} />
      </Tap>
      <TextInput
        accessibilityLabel={hint}
        placeholder={hint}
        placeholderTextColor={c.sub}
        value={q}
        onFocus={() => focus(true)}
        onBlur={() => focus(false)}
        onChangeText={set}
        style={{
          flex: 1,
          minHeight: 48,
          fontFamily: "m500",
          fontSize: 14,
          color: c.ink,
        }}
        returnKeyType="search"
        onSubmitEditing={submit}
      />
      {filter && (
        <Tap
          label="Choose search category"
          on={filter}
          style={{
            borderRadius: 30,
            backgroundColor: active ? c.tint : undefined,
          }}
        >
          <SlidersHorizontal size={20} color={active ? c.accent : c.ink} />
        </Tap>
      )}
    </View>
  );
}
const textiles = [
  ["Cotton", require("../assets/cotton.webp")],
  ["Silk", require("../assets/silk.webp")],
  ["Linen", require("../assets/linen.webp")],
  ["Denim", require("../assets/denim.webp")],
  ["Knits", require("../assets/knit.webp")],
  ["Embroidery", require("../assets/embroidered.webp")],
] as const;
function Heading({ title, on }: { title: string; on?: () => void }) {
  return (
    <View style={{ ...row, justifyContent: "space-between", flexWrap: "wrap" }}>
      <T size={20} b={800} style={{ letterSpacing: -0.65 }}>
        {title}
      </T>
      {on && (
        <Tap on={on} label={"View all " + title}>
          <T b={600} size={13} style={{ color: c.accent }}>
            View all
          </T>
        </Tap>
      )}
    </View>
  );
}
function FabricTile({ p, go }: { p: ProductSummary; go: Nav["go"] }) {
  const [failed, fail] = useState(false);
  return (
    <Tap
      on={() => go({ name: "Product", key: p.slug })}
      style={{ alignItems: "stretch", justifyContent: "flex-start", gap: 6 }}
    >
      {p.imageUrl && !failed ? (
        <Image
          style={{ width: "100%", aspectRatio: 1, borderRadius: 18 }}
          source={{
            uri: p.imageUrl.startsWith("/") ? origin + p.imageUrl : p.imageUrl,
          }}
          onError={() => fail(true)}
        />
      ) : (
        <View
          style={{
            aspectRatio: 1,
            backgroundColor: c.quiet,
            borderRadius: 18,
            alignItems: "center",
            justifyContent: "center",
          }}
        >
          <Mark name="fabric" />
          <T size={12}>No photo</T>
        </View>
      )}
      <T b={700}>{p.title}</T>
      <T b={700} style={{ color: c.accent }}>
        From {money(p.priceFrom)} / {p.unit}
      </T>
      <T size={12} style={{ color: c.sub }}>
        Min. {p.moq} {p.unit} · {p.sellerCity || p.sellerName}
      </T>
    </Tap>
  );
}
export function Home({ go, seller, rfq }: Nav) {
  const { width, fontScale } = useWindowDimensions(),
    stack = fontScale > 1.2,
    small = width < 360;
  const [scope, choose] = useState<"Fabrics" | "Suppliers" | "Buyers">(
    "Fabrics",
  );
  const [filters, toggle] = useState(false);
  const size = small ? 29 : 35;
  const destination: Route["name"] = seller
    ? rfq
      ? "Requests"
      : "Buyers"
    : rfq
      ? "New"
      : "Fabrics";
  const shortcuts: [typeof FilePenLine, string, Route["name"]][] = seller
    ? [
        [UsersRound, "Find buyers", "Buyers"],
        [FilePenLine, "My quotes", "Quotes"],
      ]
    : [
        [ClipboardList, "My requests", "Requests"],
        [FilePenLine, "Drafts", "Drafts"],
      ];
  return (
    <>
      <View style={{ gap: 12 }}>
        <SearchBar
          hint={
            scope === "Fabrics"
              ? small
                ? "Search fabrics…"
                : "Search fabrics or materials"
              : "Search " + scope.toLowerCase()
          }
          on={(q) => go({ name: scope, q })}
          filter={() => toggle(!filters)}
          active={filters || scope !== "Fabrics"}
        />
        {filters && (
          <View style={{ ...row, flexWrap: "wrap" }}>
            {(["Fabrics", "Suppliers", "Buyers"] as const)
              .filter((s) => seller || s !== "Buyers")
              .map((s) => (
                <Tap
                  key={s}
                  selected={scope === s}
                  style={{
                    paddingHorizontal: 12,
                    backgroundColor: s === scope ? c.tint : c.quiet,
                  }}
                  on={() => {
                    choose(s);
                    toggle(false);
                  }}
                >
                  <T>
                    {scope === s ? "✓ " : ""}
                    {s}
                  </T>
                </Tap>
              ))}
          </View>
        )}
      </View>
      <View
        style={{
          overflow: "hidden",
          backgroundColor: "#062D28",
          borderRadius: 24,
          padding: small ? 18 : 22,
          gap: 18,
        }}
      >
        <Image
          source={require("../assets/hero.webp")}
          resizeMode="cover"
          style={{
            position: "absolute",
            width: "100%",
            height: "100%",
            top: 0,
            left: 0,
          }}
        />
        <View
          style={{
            position: "absolute",
            inset: 0,
            backgroundColor: "rgba(0,20,16,.42)",
          }}
        />
        <View
          style={{
            gap: 2,
            alignSelf: "flex-start",
            backgroundColor: "rgba(0,20,16,.18)",
            borderRadius: 8,
          }}
        >
          <T
            size={size}
            style={{
              fontFamily: "display",
              color: c.white,
              lineHeight: size + 2,
            }}
          >
            {seller ? "Discover" : "Source fabric"}
          </T>
          <T
            size={size}
            style={{
              fontFamily: "italic",
              color: "#FFE6B6",
              lineHeight: size + 5,
            }}
          >
            {seller ? "new buyers." : "in bulk."}
          </T>
        </View>
        <Tap
          on={() => go({ name: destination })}
          style={{
            ...row,
            borderRadius: 32,
            backgroundColor: c.white,
            alignSelf: "flex-start",
            paddingHorizontal: 16,
            paddingVertical: 8,
          }}
        >
          <T b={700} size={13}>
            {seller
              ? rfq
                ? "Buyer requests"
                : "Find buyers"
              : rfq
                ? "Post a request"
                : "Browse fabrics"}
          </T>
          <ArrowRight size={17} color={c.ink} />
        </Tap>
      </View>
      {rfq && (
        <View
          style={{
            ...row,
            flexWrap: "wrap",
            backgroundColor: c.tint,
            borderRadius: 16,
            paddingVertical: 4,
            gap: 0,
          }}
        >
          {shortcuts.map(([Icon, label, name], index) => (
            <Tap
              key={name}
              on={() => go({ name })}
              style={{
                ...row,
                ...(stack ? { width: "100%" } : { flex: 1 }),
                gap: small ? 5 : 8,
              }}
            >
              {index === 1 && !stack && (
                <View
                  style={{
                    position: "absolute",
                    left: 0,
                    width: 1,
                    height: 22,
                    backgroundColor: "#C2DCD7",
                  }}
                />
              )}
              <Icon color={c.accent} size={19} strokeWidth={1.8} />
              <T size={small ? 12 : 13} b={700} style={{ color: c.accent }}>
                {label}
              </T>
              <ChevronRight color={c.accent} size={14} />
            </Tap>
          ))}
        </View>
      )}
      <Load<{ count: number }> url="notifications/unread-count">
        {({ count }) =>
          count > 0 ? (
            <Tap
              on={() => go({ name: "Alerts" })}
              style={{ ...row, backgroundColor: c.tint, paddingHorizontal: 12 }}
            >
              <Bell size={18} color={c.accent} />
              <View style={{ flex: 1 }}>
                <T b={600}>
                  {count} unread {count === 1 ? "update" : "updates"}
                </T>
              </View>
              <ChevronRight size={18} color={c.accent} />
            </Tap>
          ) : null
        }
      </Load>
      <View style={{ gap: 4 }}>
        <Heading title="Shop by fabric" on={() => go({ name: "Fabrics" })} />
        <ScrollView
          horizontal
          showsHorizontalScrollIndicator={false}
          contentContainerStyle={{ gap: 12 }}
        >
          {textiles.map(([label, img]) => (
            <Tap
              key={label}
              on={() =>
                go({
                  name: "Fabrics",
                  q:
                    label === "Knits"
                      ? "knit"
                      : label === "Embroidery"
                        ? "embroider"
                        : label,
                })
              }
              style={{ gap: 8 }}
            >
              <Image
                source={img}
                style={{
                  width: small ? 60 : 72,
                  height: small ? 66 : 78,
                  borderRadius: 16,
                }}
              />
              <T size={13} b={600}>
                {label}
              </T>
            </Tap>
          ))}
        </ScrollView>
      </View>
      <View style={{ gap: 8 }}>
        <Heading title="New arrivals" on={() => go({ name: "Fabrics" })} />
        <Load<Page<ProductSummary>> url="products?page=1&pageSize=4&sort=new">
          {(data) =>
            data.items.length ? (
              <View
                style={{
                  flexDirection: "row",
                  flexWrap: "wrap",
                  justifyContent: "space-between",
                  rowGap: 20,
                }}
              >
                {data.items.map((p) => (
                  <View key={p.id} style={{ width: stack ? "100%" : "48%" }}>
                    <FabricTile p={p} go={go} />
                  </View>
                ))}
              </View>
            ) : (
              <T style={{ color: c.sub }}>No fabrics listed yet.</T>
            )
          }
        </Load>
      </View>
      <View style={{ gap: 8 }}>
        <Heading
          title={seller ? "Find buyers" : "Meet suppliers"}
          on={() => go({ name: seller ? "Buyers" : "Suppliers" })}
        />
        <Load<Page<SupplierProfile>>
          url={(seller ? "buyers" : "suppliers") + "?page=1&pageSize=6"}
        >
          {(data) =>
            data.items.length ? (
              <ScrollView
                horizontal
                showsHorizontalScrollIndicator={false}
                contentContainerStyle={{ gap: 12 }}
              >
                {data.items.map((p) => (
                  <Tap
                    key={p.id}
                    on={() =>
                      go({
                        name: seller ? "Buyer" : "Supplier",
                        key: String(p.id),
                      })
                    }
                    style={{
                      padding: 16,
                      width: 205,
                      borderRadius: 20,
                      alignItems: "flex-start",
                      backgroundColor: c.quiet,
                      gap: 6,
                    }}
                  >
                    <T b={700}>{p.displayName}</T>
                    <T size={13} style={{ color: c.sub }}>
                      {[
                        p.businessKind?.replace(/([a-z])([A-Z])/g, "$1 $2"),
                        p.city,
                      ]
                        .filter(Boolean)
                        .join(" · ")}
                    </T>
                  </Tap>
                ))}
              </ScrollView>
            ) : (
              <T>No businesses listed yet.</T>
            )
          }
        </Load>
      </View>
    </>
  );
}
function Product({ p, go }: { p: ProductSummary; go: Nav["go"] }) {
  const [failed, set] = useState(false);
  return (
    <Tap
      on={() => go({ name: "Product", key: p.slug })}
      style={{ ...row, gap: 12, paddingVertical: 8 }}
    >
      {p.imageUrl && !failed ? (
        <Image
          source={{
            uri: p.imageUrl.startsWith("/") ? origin + p.imageUrl : p.imageUrl,
          }}
          style={{ width: 76, height: 84, borderRadius: 16 }}
          onError={() => set(true)}
        />
      ) : (
        <View style={{ width: 76, alignItems: "center" }}>
          <Mark name="fabric" />
          <T size={11}>No photo</T>
        </View>
      )}
      <View style={{ flex: 1, gap: 4 }}>
        <T b={700} size={16}>
          {p.title}
        </T>
        <T size={13} style={{ color: c.sub }}>
          {p.sellerName}
        </T>
        <T>
          From {money(p.priceFrom)} / {p.unit} · Min {p.moq}
        </T>
      </View>
      <ChevronRight size={18} color={c.sub} />
    </Tap>
  );
}
export function Market({ route, go, seller, rfq }: Nav & { route: Route }) {
  const [q, set] = useState(route.q || ""),
    [page, turn] = useState(1);
  const fabric = route.name === "Fabrics";
  if (route.name === "Product")
    return (
      <Load<ProductDetail> url={"products/" + encodeURIComponent(route.key!)}>
        {(p) => (
          <>
            <Title>{p.title}</Title>
            {p.imageUrl && (
              <Image
                source={{
                  uri: p.imageUrl.startsWith("/")
                    ? origin + p.imageUrl
                    : p.imageUrl,
                }}
                style={{ width: "100%", height: 220, borderRadius: 20 }}
                resizeMode="contain"
              />
            )}
            <T b={700} size={20}>
              From {money(p.priceFrom)} / {p.unit}
            </T>
            <T>
              Minimum {p.moq} · Dispatch in {p.dispatchDays} days
            </T>
            <T>
              {[p.material, p.fabricSpec, p.description]
                .filter(Boolean)
                .join(" · ")}
            </T>
            <Btn
              quiet
              title={p.sellerName}
              on={() =>
                go({ name: "Supplier", key: String(p.sellerBusinessId) })
              }
            />
            {rfq && !seller && (
              <Btn
                title="Create public request"
                on={() => go({ name: "New", q: p.title })}
              />
            )}
          </>
        )}
      </Load>
    );
  if (route.name === "Supplier" || route.name === "Buyer")
    return (
      <Load<SupplierProfile>
        url={(route.name === "Buyer" ? "buyers/" : "suppliers/") + route.key}
      >
        {(p) => (
          <>
            <Title>{p.displayName}</Title>
            <T>{p.businessKind?.replace(/([a-z])([A-Z])/g, "$1 $2")}</T>
            <T>{p.city}</T>
          </>
        )}
      </Load>
    );
  const query = "?page=" + page + "&pageSize=12&q=" + encodeURIComponent(q);
  return (
    <>
      <Title>{route.name}</Title>
      <SearchBar
        initial={q}
        hint={
          fabric
            ? "Find a fabric"
            : route.name === "Buyers"
              ? "Find a buyer"
              : "Find a supplier"
        }
        on={(term) => {
          turn(1);
          set(term);
        }}
      />
      <Load<Page<ProductSummary | SupplierProfile>>
        url={
          (fabric
            ? "products"
            : route.name === "Buyers"
              ? "buyers"
              : "suppliers") + query
        }
      >
        {(data) => (
          <>
            {!data.items.length && <T>No results. Try a different search.</T>}
            {data.items.map((p) =>
              "slug" in p ? (
                <Product key={p.id} p={p} go={go} />
              ) : (
                <Tap
                  key={p.id}
                  style={{ ...row, justifyContent: "space-between" }}
                  on={() =>
                    go({
                      name: route.name === "Buyers" ? "Buyer" : "Supplier",
                      key: String(p.id),
                    })
                  }
                >
                  <View style={{ flex: 1 }}>
                    <T size={17} b={700}>
                      {p.displayName}
                    </T>
                    <T>{p.city}</T>
                  </View>
                  <ChevronRight color={c.sub} />
                </Tap>
              ),
            )}
            {page > 1 && (
              <Btn quiet title="Previous" on={() => turn(page - 1)} />
            )}
            {page * data.pageSize < data.total && (
              <Btn quiet title="Next" on={() => turn(page + 1)} />
            )}
          </>
        )}
      </Load>
    </>
  );
}
