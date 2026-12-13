import React, { useEffect, useState, useCallback } from "react";
import { SafeAreaProvider, SafeAreaView } from "react-native-safe-area-context";
import {
  ActivityIndicator,
  View,
  ScrollView,
  BackHandler,
  StatusBar,
  useWindowDimensions,
  Platform,
  KeyboardAvoidingView,
} from "react-native";
import {
  ArrowLeft,
  Bell,
  UserRound,
  Search,
  House,
  Store,
} from "lucide-react-native";
import {
  useFonts,
  Manrope_500Medium,
  Manrope_600SemiBold,
  Manrope_700Bold,
  Manrope_800ExtraBold,
} from "@expo-google-fonts/manrope";
import { api, Me } from "./src/api";
import { T, Tap, Btn, row, c, Title } from "./src/ui";
import { Load, Expire } from "./src/data";
import { Auth, Account } from "./src/Auth";
import { Home, Market, Route } from "./src/Market";
import { Requests } from "./src/Requests";
const home: Route = { name: "Home" };
type AlertItem = {
  id: number;
  title?: string;
  subject?: string;
  body?: string;
  message?: string;
};
export default function App() {
  const [ready, err] = useFonts({
    m500: Manrope_500Medium,
    m600: Manrope_600SemiBold,
    m700: Manrope_700Bold,
    m800: Manrope_800ExtraBold,
  });
  return (
    <SafeAreaProvider>
      {ready || err ? <Shell /> : <ActivityIndicator />}
    </SafeAreaProvider>
  );
}
function Shell() {
  const { width } = useWindowDimensions();
  const [me, set] = useState<Me | null>(),
    [error, fail] = useState(""),
    [stack, push] = useState<Route[]>([home]);
  const login = useCallback((m: Me | null) => {
    set(m);
    push([home]);
  }, []);
  const logout = useCallback(() => login(null), [login]);
  function init() {
    fail("");
    api<Me>("auth/me")
      .then(login)
      .catch((e) => (e.status === 401 ? logout() : fail(e.message)));
  }
  useEffect(init, []);
  const route = stack[stack.length - 1],
    name = route.name;
  const back = () => push((s) => s.slice(0, -1));
  useEffect(() => {
    const sub = BackHandler.addEventListener("hardwareBackPress", () => {
      if (stack.length <= 1) return false;
      back();
      return true;
    });
    return () => sub.remove();
  }, [stack]);
  const [revision, reload] = useState(0);
  const go = (r: Route) => {
    reload((i) => i + 1);
    push((s) =>
      r.name === "Home"
        ? [home]
        : [...s.slice(0, r.name === name || name === "New" ? -1 : s.length), r],
    );
  };
  const approved =
    me?.business?.verificationStatus === "Approved" &&
    !me.roles.includes("Admin") &&
    !!me.roles.length;
  const seller = me?.business?.type === "Manufacturer";
  const showHome = approved && name === "Home";
  const tabs: [Route["name"], typeof House][] = [
    ["Home", House],
    ["Fabrics", Search],
    ["Suppliers", Store],
    ["Account", UserRound],
  ];
  function page(rfq: boolean) {
    const nav = { go, seller, rfq };
    if (showHome) return <Home {...nav} />;
    if (name === "Alerts")
      return (
        <>
          <Title>Notifications</Title>
          <Load<AlertItem[] | { items: AlertItem[] }> url="notifications">
            {(res) => {
              const list = Array.isArray(res) ? res : res.items;
              return list.length ? (
                list.map((n) => (
                  <View key={n.id}>
                    <T b={700}>{n.title || n.subject}</T>
                    <T>{n.body || n.message}</T>
                  </View>
                ))
              ) : (
                <T>No notifications yet.</T>
              );
            }}
          </Load>
        </>
      );
    if (["Request", "New", "Drafts", "Quotes", "Requests"].includes(name))
      return rfq ? (
        <Requests {...nav} route={route} />
      ) : (
        <T>Requests are unavailable.</T>
      );
    return <Market {...nav} route={route} />;
  }
  return (
    <Expire.Provider value={logout}>
      <SafeAreaView
        style={{ flex: 1, backgroundColor: showHome ? c.stage : c.canvas }}
      >
        <StatusBar barStyle="dark-content" />
        <KeyboardAvoidingView
          behavior={Platform.OS === "ios" ? "padding" : undefined}
          style={{
            flex: 1,
            width: "100%",
            maxWidth: 600,
            alignSelf: "center",
            paddingHorizontal: showHome ? (width < 360 ? 3 : 5) : 0,
          }}
        >
          <View
            style={{
              flex: 1,
              backgroundColor: c.white,
              ...(showHome && {
                borderRadius: 16,
                boxShadow:
                  "-3px 0px 10px rgba(0,0,0,.045),3px 0px 10px rgba(0,0,0,.045),0px 6px 16px rgba(0,0,0,.025)",
              }),
            }}
          >
            <View
              style={{ ...row, minHeight: 56, paddingHorizontal: 12, gap: 0 }}
            >
              {stack.length > 1 && (
                <Tap label="Back" on={back}>
                  <ArrowLeft color={c.ink} />
                </Tap>
              )}
              <View style={{ flex: 1, paddingLeft: 6 }}>
                <T size={19} b={800} style={{ letterSpacing: -0.8 }}>
                  Fabricwala
                  <T size={21} b={800} style={{ color: c.accent }}>
                    .
                  </T>
                </T>
              </View>
              {showHome &&
                (
                  [
                    [Search, "Fabrics"],
                    [Bell, "Alerts"],
                    [UserRound, "Account"],
                  ] as const
                ).map(([Icon, tab]) => (
                  <Tap key={tab} label={tab} on={() => go({ name: tab })}>
                    <Icon size={22} strokeWidth={1.8} color={c.ink} />
                  </Tap>
                ))}
            </View>
            <ScrollView
              key={revision + JSON.stringify(stack)}
              keyboardShouldPersistTaps="handled"
              contentContainerStyle={{
                gap: showHome ? 24 : 16,
                paddingHorizontal: width < 360 ? 16 : 20,
                paddingTop: showHome ? 4 : 16,
                paddingBottom: 32,
              }}
            >
              {me === undefined ? (
                error ? (
                  <>
                    <T>{error}</T>
                    <Btn title="Retry" on={init} />
                  </>
                ) : (
                  <ActivityIndicator />
                )
              ) : !me ? (
                <Auth login={login} />
              ) : !approved || name === "Account" ? (
                <Account me={me} login={login} logout={logout} />
              ) : (
                <Load<{ Rfq: boolean }> url="features">
                  {(flags) => page(!!flags.Rfq)}
                </Load>
              )}
            </ScrollView>
            {approved && (
              <View
                style={{
                  ...row,
                  paddingVertical: 8,
                  borderTopWidth: 1,
                  borderColor: c.line,
                  gap: 0,
                }}
              >
                {tabs.map(([tab, Icon]) => (
                  <Tap
                    key={tab}
                    selected={name === tab}
                    style={{ flex: 1, gap: 4 }}
                    on={() =>
                      push(tab === "Home" ? [home] : [home, { name: tab }])
                    }
                  >
                    <Icon
                      size={22}
                      color={name === tab ? c.rust : c.ink}
                      strokeWidth={name === tab ? 2.4 : 1.75}
                    />
                    <T
                      size={11}
                      b={name === tab ? 800 : 500}
                      style={{
                        color: name === tab ? c.rust : c.ink,
                        textDecorationLine: name === tab ? "underline" : "none",
                      }}
                    >
                      {tab}
                    </T>
                  </Tap>
                ))}
              </View>
            )}
          </View>
        </KeyboardAvoidingView>
      </SafeAreaView>
    </Expire.Provider>
  );
}
