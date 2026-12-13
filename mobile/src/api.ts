import { Platform } from "react-native";
export type {
  Me,
  ProductSummary,
  ProductDetail,
  RfqDetail,
  RfqSummary,
  MyQuotationRow,
  Page,
} from "../../client/src/api/types";
export interface SupplierProfile {
  id: number;
  displayName: string;
  city: string | null;
  businessKind: string | null;
}
export const origin = (process.env.EXPO_PUBLIC_API_URL || "").replace(
  /\/+$/,
  "",
);
export class HttpError extends Error {
  constructor(
    public status: number,
    message: string,
  ) {
    super(message);
  }
}
let refresh: Promise<void> | undefined;
export async function api<T = void>(
  path: string,
  body?: object,
  method = body ? "POST" : "GET",
  retry = true,
): Promise<T> {
  if (!origin && Platform.OS !== "web")
    throw Error(
      "Set EXPO_PUBLIC_API_URL to the Fabricwala server origin and restart Expo.",
    );
  if (
    origin &&
    !/^https:\/\/[^/]+$/i.test(origin) &&
    !(
      __DEV__ &&
      /^http:\/\/(localhost|127\.0\.0\.1|10\.0\.2\.2)(:\d+)?$/.test(origin)
    )
  )
    throw Error("Use an HTTPS API origin without a path.");
  const headers: Record<string, string> = { Accept: "application/json" };
  if (method !== "GET") {
    const csrf = await api<{ token: string; requestToken?: string }>(
      "auth/csrf",
    );
    headers["X-CSRF-TOKEN"] = csrf.token || csrf.requestToken || "";
    if (body) headers["Content-Type"] = "application/json";
  }
  const ctrl = new AbortController(),
    timer = setTimeout(() => ctrl.abort(), 15000);
  let response: Response, raw: string;
  try {
    response = await fetch(origin + "/api/v1/" + path, {
      method,
      credentials: "include",
      headers,
      body: JSON.stringify(body),
      signal: ctrl.signal,
    });
    raw = await response.text();
  } catch {
    throw Error("Server unreachable. Check your connection and try again.");
  } finally {
    clearTimeout(timer);
  }
  if (
    response.status === 401 &&
    retry &&
    (!path.startsWith("auth/") || path === "auth/me")
  ) {
    refresh ??= api<void>("auth/refresh", undefined, "POST", false).finally(
      () => {
        refresh = undefined;
      },
    );
    await refresh;
    return api<T>(path, body, method, false);
  }
  let result;
  try {
    result = raw ? JSON.parse(raw) : undefined;
  } catch {
    if (response.ok) throw Error("Check the API origin. Expected JSON.");
  }
  if (!response.ok)
    throw new HttpError(
      response.status,
      Object.values(result?.errors || {})
        .flat()
        .join(" ") ||
        result?.detail ||
        result?.message ||
        result?.title ||
        "Request failed (" + response.status + "). Try again.",
    );
  return result;
}
