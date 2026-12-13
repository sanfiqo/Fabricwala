export type Filters = Record<string, string>;
export type SearchState = {
  q: string;
  filters: Filters;
  page: number;
  labels: Filters;
};
export const sorts: Filters = {
  popular: "Popular",
  new: "Newest",
  "price-asc": "Price ↑",
  "price-desc": "Price ↓",
  "moq-asc": "Lowest MOQ",
};
export const fields: Filters = {
  categoryId: "Category",
  minPrice: "Min ₹",
  maxPrice: "Max ₹",
  maxMoq: "Max MOQ",
  material: "Material",
  colour: "Colour",
  size: "Size",
  season: "Season",
  stateId: "State",
  state: "State",
  sellerCityId: "Seller city",
  sort: "Sort",
  cityId: "City",
  businessKind: "Business type",
};
export function invalid(f: Filters) {
  for (const key of ["minPrice", "maxPrice"])
    if (f[key] && !/^\d{1,12}(\.\d{1,2})?$/.test(f[key]))
      return "Use a positive price or zero, with up to two decimal places.";
  if (f.minPrice && f.maxPrice && +f.minPrice > +f.maxPrice)
    return "Minimum price exceeds maximum price.";
  if (
    f.maxMoq &&
    (!/^\d+$/.test(f.maxMoq) || +f.maxMoq < 1 || +f.maxMoq > 2147483647)
  )
    return "MOQ must be a positive whole number up to 2,147,483,647.";
  return "";
}
export function params(state: SearchState) {
  return Object.entries({
    ...state.filters,
    q: state.q.trim(),
    page: state.page,
    pageSize: 12,
  })
    .filter(([, v]) => v !== "")
    .map(([k, v]) => k + "=" + encodeURIComponent(v))
    .join("&");
}
export function payload(state: SearchState) {
  return Object.fromEntries(
    Object.entries({ ...state.filters, q: state.q.trim() })
      .filter(([, v]) => v !== "")
      .map(([key, v]) => [key, /Id$|Price$|Moq$/.test(key) ? Number(v) : v]),
  );
}
export function restore(raw: Record<string, unknown>): SearchState {
  const filters: Filters = {};
  for (const [k, v] of Object.entries(raw))
    if (Object.hasOwn(fields, k) && v != null && v !== "")
      filters[k] = String(v);
  return { q: String(raw.q ?? ""), filters, page: 1, labels: {} };
}
