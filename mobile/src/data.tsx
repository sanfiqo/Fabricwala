import React, { useEffect, useState, useRef } from "react";
import { ActivityIndicator, View } from "react-native";
import { api, HttpError } from "./api";
import { T, c, Btn } from "./ui";
export const Expire = React.createContext(() => {});
export function useAction() {
  const [busy, setBusy] = useState(false),
    [error, setError] = useState(""),
    lock = useRef(false),
    expire = React.useContext(Expire);
  async function run(task: () => Promise<void>) {
    if (lock.current) return;
    lock.current = true;
    setBusy(true);
    setError("");
    try {
      await task();
    } catch (e) {
      if (e instanceof HttpError && e.status === 401) expire();
      setError((e as Error).message);
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  return {
    run,
    busy,
    feedback: busy ? (
      <ActivityIndicator color={c.accent} />
    ) : error ? (
      <View accessibilityRole="alert">
        <T style={{ color: c.accent }}>{error}</T>
      </View>
    ) : null,
  };
}
export function Load<D>({
  url,
  children,
}: {
  url: string;
  children: (data: D) => React.ReactNode;
}) {
  const [value, set] = useState<{ key: string; data: D }>(),
    [error, fail] = useState(""),
    [n, retry] = useState(0),
    expire = React.useContext(Expire);
  useEffect(() => {
    let current = true;
    fail("");
    api<D>(url)
      .then((data) => {
        if (current) set({ key: url, data });
      })
      .catch((e) => {
        if (!current) return;
        if (e.status === 401) expire();
        fail(e.message);
      });
    return () => {
      current = false;
    };
  }, [url, n, expire]);
  if (value?.key === url) return <>{children(value.data)}</>;
  return error ? (
    <>
      <T>{error}</T>
      <Btn quiet title="Retry" on={() => retry(n + 1)} />
    </>
  ) : (
    <ActivityIndicator accessibilityLabel="Loading" color={c.accent} />
  );
}
