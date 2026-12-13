import { Suggestions } from "./Suggestions";
import { remember, usePicks } from "./Picks";
import React, { useEffect, useState } from "react";
import { View } from "react-native";
import { Btn, Field, Tap, T, c, row, Title } from "./ui";
import { api, Page, ProductSummary, SupplierProfile } from "./api";
import { Load, useAction } from "./data";
import {
  Filters,
  SearchState,
  fields,
  sorts,
  invalid,
  params,
  payload,
  restore,
} from "./search";
type Option = { id?: number; name?: string; value?: string; count?: number };
type Facets = {
  total: number;
  categories: Option[];
  materials: Option[];
  colours: Option[];
  sizes: Option[];
  seasons: Option[];
  states: Option[];
  cities: Option[];
};
type Entry = { id: number; name: string; filters: Record<string, unknown> };
type Panel = "filters" | "saved" | "save" | "sort" | null;
const wrap = { ...row, flexWrap: "wrap" as const };
function useDelay<T>(value: T) {
  const [ready, set] = useState(value);
  useEffect(() => {
    const timer = setTimeout(() => set(value), 420);
    return () => clearTimeout(timer);
  }, [value]);
  return ready;
}
function Chip({
  label,
  on,
  selected = false,
}: {
  label: string;
  on: () => void;
  selected?: boolean;
}) {
  return (
    <Tap
      selected={selected}
      on={on}
      style={{
        backgroundColor: selected ? c.tint : c.quiet,
        paddingHorizontal: 12,
      }}
    >
      <T size={13} b={600} style={{ color: selected ? c.active : c.ink }}>
        {selected ? "✓ " : ""}
        {label}
      </T>
    </Tap>
  );
}
function Choices({
  field,
  items,
  draft,
  pick,
}: {
  field: string;
  items: Option[];
  draft: SearchState;
  pick: (k: string, value: string, label: string) => void;
}) {
  const [query, set] = useState("");
  if (!items.length) return null;
  const list = items.filter((x) =>
    (x.name ?? x.value ?? "").toLowerCase().includes(query.toLowerCase()),
  );
  return (
    <View style={{ gap: 8 }}>
      <T b={700}>{fields[field]}</T>
      {items.length > 10 && (
        <Field
          label={"Find " + fields[field].toLowerCase()}
          value={query}
          onChangeText={set}
        />
      )}
      <View style={wrap}>
        {list.slice(0, 15).map((x) => {
          const value = String(x.id ?? x.value),
            label = x.name ?? x.value ?? value,
            selected = draft.filters[field] === value;
          return (
            <Chip
              key={value}
              label={label + (x.count != null ? " (" + x.count + ")" : "")}
              selected={selected}
              on={() => pick(field, selected ? "" : value, label)}
            />
          );
        })}
      </View>
      {list.length > 15 && (
        <T size={12}>Type to narrow {list.length} options.</T>
      )}
      {!list.length && <T>No matching options.</T>}
    </View>
  );
}
function Editor({
  scope,
  state,
  apply,
  cancel,
}: {
  scope: string;
  state: SearchState;
  apply: (s: SearchState) => void;
  cancel: () => void;
}) {
  const [draft, set] = useState({ ...state, page: 1 }),
    f = draft.filters,
    problem = invalid(f);
  const fabric = scope === "Fabrics",
    buyer = scope === "Buyers";
  const url = useDelay(
    problem ? "" : "products/filters?" + params({ ...draft, q: state.q }),
  );
  function pick(key: string, value: string, label = "") {
    const filters = { ...f },
      labels = { ...draft.labels };
    if (key === "stateId") {
      delete filters.state;
      delete filters.sellerCityId;
    }
    if (value) {
      filters[key] = value;
      labels[key] = label || value;
    } else {
      delete filters[key];
      delete labels[key];
    }
    set({ ...draft, filters, labels });
  }
  const props = { draft, pick };
  return (
    <>
      <View style={wrap}>
        <Chip label="Cancel" on={cancel} />
        <Chip
          label="Reset filters"
          on={() => set({ ...draft, filters: {}, labels: {} })}
        />
      </View>
      {Object.keys(f).length > 0 && (
        <View style={wrap}>
          {Object.keys(f).map((k) => (
            <Chip
              key={k}
              label={fields[k] + " " + (draft.labels[k] || f[k]) + " ×"}
              on={() => pick(k, "")}
            />
          ))}
        </View>
      )}
      {fabric && (
        <View style={row}>
          {["minPrice", "maxPrice"].map((k) => (
            <View key={k} style={{ flex: 1 }}>
              <Field
                label={fields[k]}
                value={f[k] || ""}
                keyboardType="decimal-pad"
                onChangeText={(v) => pick(k, v)}
              />
            </View>
          ))}
        </View>
      )}
      {!buyer && (
        <Field
          label="Maximum MOQ"
          value={f.maxMoq || ""}
          keyboardType="number-pad"
          onChangeText={(v) => pick("maxMoq", v)}
        />
      )}
      {problem ? <T style={{ color: "#98351F" }}>{problem}</T> : null}
      <Btn title="Apply filters" disabled={!!problem} on={() => apply(draft)} />
      {fabric ? (
        !problem &&
        url && (
          <Load<Facets> url={url}>
            {(data) => (
              <>
                <T b={700}>{data.total} matching fabrics</T>
                {(
                  [
                    ["categoryId", data.categories],
                    ["material", data.materials],
                    ["colour", data.colours],
                    ["size", data.sizes],
                    ["season", data.seasons],
                    ["stateId", data.states],
                    ["sellerCityId", data.cities],
                  ] as [string, Option[]][]
                ).map(([field, items]) => (
                  <Choices key={field} {...props} field={field} items={items} />
                ))}
              </>
            )}
          </Load>
        )
      ) : (
        <>
          <Load<
            { businessKind: string; name: string; businessType: string }[]
          > url="businesses/onboarding/business-kinds">
            {(options) => (
              <Choices
                {...props}
                field="businessKind"
                items={options
                  .filter(
                    (o) =>
                      o.businessType === (buyer ? "Retailer" : "Manufacturer"),
                  )
                  .map((o) => ({ name: o.name, value: o.businessKind }))}
              />
            )}
          </Load>
          <Load<Option[]> url="cities">
            {(items) => <Choices {...props} field="cityId" items={items} />}
          </Load>
        </>
      )}
      <Btn title="Show results" disabled={!!problem} on={() => apply(draft)} />
      <Btn quiet title="Discard changes" on={cancel} />
    </>
  );
}
function Saved({
  state,
  save,
  apply,
  close,
}: {
  state: SearchState;
  save: boolean;
  apply: (s: SearchState) => void;
  close: (saved?: boolean) => void;
}) {
  const [name, set] = useState(state.q.slice(0, 100)),
    [page, turn] = useState(1),
    [version, bump] = useState(0),
    [remove, ask] = useState<number>();
  const { run, busy, feedback } = useAction();
  return (
    <>
      <T size={18} b={700}>
        {save ? "Save fabric search" : "Saved searches"}
      </T>
      {save ? (
        <>
          <Field
            label="Search name"
            maxLength={100}
            value={name}
            onChangeText={set}
          />
          <Btn
            title="Save to account"
            disabled={busy || !name.trim()}
            on={() =>
              run(async () => {
                await api("saved-searches", {
                  name: name.trim(),
                  filters: payload(state),
                });
                close(true);
              })
            }
          />
        </>
      ) : (
        <Load<Page<Entry>>
          key={version}
          url={"saved-searches?page=" + page + "&pageSize=10"}
        >
          {(data) => (
            <>
              {!data.items.length && <T>No saved searches yet.</T>}
              {data.items.map((entry) => (
                <View key={entry.id} style={row}>
                  <Tap
                    style={{ flex: 1, alignItems: "flex-start" }}
                    on={() => apply(restore(entry.filters))}
                  >
                    <T b={700}>{entry.name}</T>
                    <T size={12}>Run search →</T>
                  </Tap>
                  {remove === entry.id ? (
                    <>
                      <Chip label="Cancel" on={() => ask(undefined)} />
                      <Btn
                        quiet
                        title="Delete"
                        disabled={busy}
                        on={() =>
                          run(async () => {
                            await api(
                              "saved-searches/" + entry.id,
                              undefined,
                              "DELETE",
                            );
                            ask(undefined);
                            if (page > 1 && data.items.length === 1)
                              turn(page - 1);
                            bump(version + 1);
                          })
                        }
                      />
                    </>
                  ) : (
                    <Chip label="Remove" on={() => ask(entry.id)} />
                  )}
                </View>
              ))}
              {page > 1 && <Chip label="Previous" on={() => turn(page - 1)} />}
              {page * 10 < data.total && (
                <Chip label="Next" on={() => turn(page + 1)} />
              )}
            </>
          )}
        </Load>
      )}
      {feedback}
      <Btn quiet title="Close" disabled={busy} on={() => close()} />
    </>
  );
}
type Result = ProductSummary | SupplierProfile;
export function Discovery({
  scope,
  initial,
  open,
  render,
}: {
  scope: string;
  initial: SearchState;
  open?: boolean;
  render: (p: Result, state: SearchState) => React.ReactNode;
}) {
  const [state, set] = useState(initial),
    [panel, show] = useState<Panel>(open ? "filters" : null),
    [notice, tell] = useState("");
  const fabric = scope === "Fabrics",
    f = state.filters;
  const { change } = usePicks();
  const query = useDelay(state.q),
    busy = query !== state.q;
  useEffect(() => {
    if (busy || panel) return;
    const t = setTimeout(() => remember(change, scope, query), 1100);
    return () => clearTimeout(t);
  }, [busy, panel, scope, query]);
  function apply(next: SearchState) {
    set(next);
    show(null);
    tell("");
  }
  function remove(key: string) {
    const filters = { ...f };
    delete filters[key];
    apply({ ...state, page: 1, filters });
  }
  const reset = () => apply(restore({}));
  return (
    <>
      <Title>{scope}</Title>
      <Field
        label={
          fabric ? "Search fabrics or materials" : "Search by business name"
        }
        value={state.q}
        maxLength={fabric ? 200 : 100}
        onChangeText={(q) => {
          tell("");
          set({ ...state, q, page: 1 });
        }}
        onSubmitEditing={() => remember(change, scope, state.q)}
        returnKeyType="search"
      />
      {panel === "filters" ? (
        <Editor
          key={scope}
          state={state}
          scope={scope}
          apply={(next) => apply({ ...next, q: state.q })}
          cancel={() => show(null)}
        />
      ) : panel === "saved" || panel === "save" ? (
        <Saved
          state={state}
          save={panel === "save"}
          apply={apply}
          close={(saved) => {
            if (saved) tell("Search saved to your account.");
            show(null);
          }}
        />
      ) : (
        <>
          <View style={wrap}>
            <Chip label="Filters" on={() => show("filters")} />
            {fabric && (
              <>
                <Chip
                  selected={panel === "sort"}
                  label={sorts[f.sort] || "Sort"}
                  on={() => show(panel === "sort" ? null : "sort")}
                />
                <Chip label="Saved" on={() => show("saved")} />
              </>
            )}
            {(!!state.q || Object.keys(f).length > 0) && (
              <Chip label="Clear all" on={reset} />
            )}
          </View>
          {fabric && panel === "sort" && (
            <View style={wrap}>
              {Object.entries(sorts).map(([sort, label]) => (
                <Chip
                  key={sort}
                  selected={sort === f.sort}
                  label={label}
                  on={() =>
                    apply({
                      ...state,
                      page: 1,
                      filters: { ...f, sort },
                      labels: { ...state.labels, sort: label },
                    })
                  }
                />
              ))}
            </View>
          )}
          {Object.keys(f).length > 0 && (
            <View style={wrap}>
              {Object.keys(f).map((k) => (
                <Chip
                  key={k}
                  label={
                    fields[k] +
                    " " +
                    (state.labels[k] || (k === "sort" ? sorts[f[k]] : f[k])) +
                    " ×"
                  }
                  on={() => remove(k)}
                />
              ))}
            </View>
          )}
          {!!notice && <T>{notice}</T>}
          {busy ? (
            <T>Searching…</T>
          ) : (
            <Load<Page<Result>>
              url={
                (fabric
                  ? "products"
                  : scope === "Buyers"
                    ? "buyers"
                    : "suppliers") +
                "?" +
                params(state)
              }
            >
              {(data) => (
                <>
                  <Suggestions
                    q={state.q}
                    scope={scope}
                    results={data.items.map((x) =>
                      "title" in x ? x.title : x.displayName,
                    )}
                    choose={(q) => {
                      remember(change, scope, q);
                      apply({ ...state, q, page: 1 });
                    }}
                  />
                  <View style={{ ...wrap, justifyContent: "space-between" }}>
                    <T b={700}>
                      {data.total} results · Page {state.page}
                    </T>
                    {fabric && (
                      <Tap on={() => show("save")}>
                        <T b={700} style={{ color: c.accent }}>
                          Save search
                        </T>
                      </Tap>
                    )}
                  </View>
                  {!data.items.length && (
                    <>
                      <T>No matches. Try another term or remove a filter.</T>
                      <Btn quiet title="Reset search" on={reset} />
                    </>
                  )}
                  {data.items.map((p) => render(p, state))}
                  {state.page > 1 && (
                    <Btn
                      quiet
                      title="Previous"
                      on={() => set({ ...state, page: state.page - 1 })}
                    />
                  )}
                  {state.page * data.pageSize < data.total && (
                    <Btn
                      quiet
                      title="Next"
                      on={() => set({ ...state, page: state.page + 1 })}
                    />
                  )}
                </>
              )}
            </Load>
          )}
        </>
      )}
    </>
  );
}
