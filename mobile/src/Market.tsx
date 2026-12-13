import React, { useState } from "react";
import { View, Image, useWindowDimensions, TextInput } from "react-native";
import { ArrowUpRight, Search, ChevronRight } from "lucide-react-native";
import { T, Title, Mark, Tap, Btn, c, row, shade, Photo } from "./ui";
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
}: {
  initial?: string;
  on: (q: string) => void;
  hint: string;
}) {
  const [q, set] = useState(initial),
    [focused, focus] = useState(false);
  const submit = () => on(q.trim());
  return (
    <View
      style={{
        ...row,
        backgroundColor: c.white,
        boxShadow: shade,
        borderRadius: 60,
        paddingLeft: 20,
        paddingRight: 4,
        minHeight: 56,
        borderWidth: 1,
        borderColor: focused ? c.rust : c.line,
      }}
    >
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
      <Tap label="Search" on={submit} style={{ borderRadius: 30 }}>
        <Search color={c.ink} size={22} />
      </Tap>
    </View>
  );
}
export function Home({ go, seller, rfq }: Nav) {
  const { width, fontScale } = useWindowDimensions(),
    stack = fontScale > 1.2;
  const services: [
    React.ComponentProps<typeof Mark>["name"],
    string,
    Route["name"],
  ][] = [
    ["fabric", "Fabrics", "Fabrics"],
    ["mill", "Suppliers", "Suppliers"],
  ];
  if (seller) services.push(["request", "Buyers", "Buyers"]);
  if (rfq) {
    if (!seller) services.push(["request", "Post request", "New"]);
    services.push(
      ["inbox", seller ? "Buyer needs" : "My requests", "Requests"],
      [
        seller ? "request" : "draft",
        seller ? "My quotes" : "Drafts",
        seller ? "Quotes" : "Drafts",
      ],
    );
  }
  services.push(["profile", "My business", "Account"]);
  return (
    <>
      <View
        style={{
          ...row,
          flexDirection: stack ? "column" : "row",
          minHeight: width < 360 ? 210 : 244,
          justifyContent: "space-between",
        }}
      >
        <View style={{ gap: 8, alignItems: "center" }}>
          <Photo />
          <T size={10} b={600} style={{ letterSpacing: 1, color: c.sub }}>
            FABRIC EDIT
          </T>
        </View>
        <View style={{ gap: 12, ...(!stack && { flex: 1 }) }}>
          <T size={width < 360 ? 23 : 29} b={800}>
            Find your{"\n"}
            <T size={width < 360 ? 23 : 29} b={800} style={{ color: c.rust }}>
              fabric
            </T>{" "}
            match.
          </T>
          <T size={13} style={{ color: c.sub }}>
            Discover mills and wholesalers.
          </T>
          <Tap
            label="Explore fabrics"
            solid
            on={() => go({ name: "Fabrics" })}
            style={{
              backgroundColor: c.accent,
              borderRadius: 30,
              alignSelf: "flex-start",
            }}
          >
            <ArrowUpRight color={c.ink} />
          </Tap>
        </View>
      </View>
      <View style={{ marginTop: width < 360 || stack ? -12 : -24 }}>
        <SearchBar
          hint="Search fabrics or materials"
          on={(q) => go({ name: "Fabrics", q })}
        />
      </View>
      <View
        style={{
          flexDirection: "row",
          flexWrap: "wrap",
          rowGap: 20,
          marginVertical: 8,
        }}
      >
        {services.map(([icon, label, name]) => (
          <Tap
            key={name}
            on={() => go({ name })}
            style={{
              width: stack ? "50%" : "33.33%",
              justifyContent: "flex-start",
              gap: 8,
            }}
          >
            <Mark name={icon} />
            <T size={13} b={600} style={{ textAlign: "center" }}>
              {label}
            </T>
          </Tap>
        ))}
      </View>
      <View style={{ ...row, justifyContent: "space-between" }}>
        <T b={700} size={19}>
          Latest fabrics
        </T>
        <Tap on={() => go({ name: "Fabrics" })}>
          <T style={{ color: c.rust }}>View all</T>
        </Tap>
      </View>
      <Load<Page<ProductSummary>> url="products?page=1&pageSize=4&sort=new">
        {(data) =>
          data.items.length ? (
            data.items.map((p) => <Product key={p.id} p={p} go={go} />)
          ) : (
            <T>No fabrics listed yet.</T>
          )
        }
      </Load>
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
