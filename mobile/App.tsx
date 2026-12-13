import { PicksProvider, PicksPage, Wishlist } from "./src/Picks";
import { Samples } from "./src/Samples";
import { Matches } from "./src/Matches";
import type { SearchState } from "./src/search";
import { LinearGradient } from "expo-linear-gradient";
import { BlurView } from "expo-blur";
import {
  DMSerifDisplay_400Regular,
  DMSerifDisplay_400Regular_Italic,
} from "@expo-google-fonts/dm-serif-display";
import Svg, { Path } from "react-native-svg";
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
    display: DMSerifDisplay_400Regular,
    italic: DMSerifDisplay_400Regular_Italic,
  });
  return (
    <SafeAreaProvider>
      {ready || err ? <Shell /> : <ActivityIndicator />}
    </SafeAreaProvider>
  );
}
function Shell() {
  const { width, fontScale } = useWindowDimensions();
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
  const go = (r: Route, restore?: SearchState) => {
    if (restore) {
      push((s) => [
        ...s.slice(0, -1),
        { ...s[s.length - 1], search: restore, openFilters: false },
        r,
      ]);
      return;
    }
    reload((i) => i + 1);
    push((s) =>
      r.name === "Home"
        ? [home]
        : [
            ...s.slice(
              0,
              r.name === name || name === "New" || name === "SampleForm"
                ? -1
                : s.length,
            ),
            r,
          ],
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
    ["Alerts", Bell],
    ["Account", UserRound],
  ];
  function page(rfq: boolean) {
    const nav = { go, seller, rfq };
    if (name === "Tools" || name === "Compare")
      return <PicksPage nav={nav} route={route} />;
    if (name === "Matches" && rfq) return <Matches {...nav} />;
    if (name === "Wishlist" && !seller) return <Wishlist {...nav} />;
    if (["SampleForm", "Sample", "Samples"].includes(name))
      return <Samples {...nav} route={route} />;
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
      <PicksProvider
        id={"fw.picks.v1." + me?.userId + "." + me?.business?.id}
        key={JSON.stringify([me?.userId, me?.business?.id])}
      >
        <SafeAreaView
          style={{ flex: 1, backgroundColor: showHome ? c.tint : c.canvas }}
        >
          <StatusBar barStyle="dark-content" />
          <KeyboardAvoidingView
            behavior={Platform.OS === "ios" ? "padding" : undefined}
            style={{
              flex: 1,
              width: "100%",
              maxWidth: 600,
              alignSelf: "center",
              paddingHorizontal: 0,
            }}
          >
            <View
              style={{
                flex: 1,
                backgroundColor: showHome ? c.canvas : c.white,
              }}
            >
              {showHome && (
                <LinearGradient
                  pointerEvents="none"
                  colors={[c.tint, c.ivory, c.canvas]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 0.85, y: 0.7 }}
                  style={{ position: "absolute", inset: 0 }}
                />
              )}
              <View
                style={{ ...row, minHeight: 64, paddingHorizontal: 12, gap: 0 }}
              >
                {stack.length > 1 && (
                  <Tap label="Back" on={back}>
                    <ArrowLeft color={c.ink} />
                  </Tap>
                )}
                <View style={{ ...row, flex: 1, paddingLeft: 6, gap: 7 }}>
                  <Svg width={29} height={29} viewBox="0 0 32 32">
                    <Path
                      fill={c.accent}
                      d="M1 11L11 1H19L1 19Z M1 23L23 1H31L1 31Z M13 23L23 13H31L13 31Z"
                    />
                  </Svg>
                  <View style={{ flex: 1 }}>
                    <T size={23} b={800} style={{ letterSpacing: -1.2 }}>
                      Fabricwala
                    </T>
                  </View>
                </View>
                {showHome && (
                  <Tap label="Sourcing tools" on={() => go({ name: "Tools" })}>
                    <T b={700} style={{ color: c.accent }}>
                      Tools
                    </T>
                  </Tap>
                )}
                {showHome &&
                  (
                    [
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
                  gap: 16,
                  paddingHorizontal: showHome ? 0 : width < 360 ? 16 : 20,
                  paddingTop: showHome ? 0 : 16,
                  paddingBottom: showHome ? 116 * fontScale : 32,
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
                    borderTopWidth: showHome ? 0 : 1,
                    ...(showHome && {
                      position: "absolute",
                      bottom: 0,
                      left: 0,
                      right: 0,
                      backgroundColor: "rgba(255,255,255,.91)",
                      borderRadius: 0,
                      boxShadow: "0px 4px 22px rgba(15,61,49,.15)",
                    }),
                    borderColor: c.line,
                    gap: 0,
                  }}
                >
                  {showHome && (
                    <BlurView
                      pointerEvents="none"
                      intensity={30}
                      tint="light"
                      style={{
                        position: "absolute",
                        inset: 0,
                        borderRadius: 0,
                        overflow: "hidden",
                      }}
                    />
                  )}
                  {tabs.map(([tab, Icon]) => (
                    <Tap
                      key={tab}
                      selected={name === tab}
                      style={{ flex: 1, gap: 4 }}
                      on={() =>
                        push(tab === "Home" ? [home] : [home, { name: tab }])
                      }
                    >
                      <View
                        style={{
                          paddingVertical: 3,
                          paddingHorizontal: 14,
                          borderRadius: 20,
                          backgroundColor: name === tab ? c.tint : undefined,
                        }}
                      >
                        <Icon
                          size={22}
                          color={name === tab ? c.accent : c.ink}
                          strokeWidth={name === tab ? 2.4 : 1.75}
                        />
                      </View>
                      <T
                        size={11}
                        b={name === tab ? 800 : 500}
                        style={{
                          color: name === tab ? c.accent : c.ink,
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
      </PicksProvider>
    </Expire.Provider>
  );
}
