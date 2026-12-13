import React, { useState } from "react";
import {
  View,
  Text,
  Pressable,
  TextInput,
  TextInputProps,
  TextStyle,
  ViewStyle,
  useWindowDimensions,
  Image,
} from "react-native";
import Svg, { Path } from "react-native-svg";
export const c = {
  ivory: "#FAF5ED",
  stage: "#F4F4F4",
  canvas: "#F9FBFA",
  white: "#FFFFFF",
  quiet: "#F7F7F7",
  press: "#F2F2F2",
  ink: "#17221F",
  sub: "#60706B",
  accent: "#006B63",
  active: "#004E48",
  hover: "#005B54",
  tint: "#E5F3EF",
  border: "#858585",
  line: "#E3EBE8",
};
export const row: ViewStyle = {
  flexDirection: "row",
  alignItems: "center",
  gap: 8,
};
export const shade = "0px 8px 24px rgba(0,0,0,0.06)";
export function T({
  children,
  size = 14,
  b = 500,
  style,
}: {
  children: React.ReactNode;
  size?: number;
  b?: number;
  style?: TextStyle;
}) {
  return (
    <Text
      style={{
        fontFamily: "m" + b,
        color: c.ink,
        fontSize: size,
        lineHeight: Math.ceil(size * (size >= 26 ? 1.14 : 1.42)),
        letterSpacing: size >= 26 ? -1 : 0,
        ...style,
      }}
    >
      {children}
    </Text>
  );
}
export function Tap({
  children,
  on,
  label,
  style,
  selected = false,
  disabled = false,
  solid = false,
}: {
  children: React.ReactNode;
  on: () => void;
  label?: string;
  style?: ViewStyle;
  selected?: boolean;
  disabled?: boolean;
  solid?: boolean;
}) {
  const [focus, set] = useState(false);
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={label}
      disabled={disabled}
      accessibilityState={{ selected, disabled }}
      onFocus={() => set(true)}
      onBlur={() => set(false)}
      onPress={on}
      style={({ pressed }) => ({
        minHeight: 48,
        minWidth: 48,
        alignItems: "center",
        justifyContent: "center",
        borderRadius: 14,
        ...style,
        ...(pressed && { backgroundColor: solid ? c.active : c.press }),
        ...(focus && {
          outlineWidth: 2,
          outlineColor: c.accent,
          outlineOffset: 1,
        }),
        opacity: disabled ? 0.6 : 1,
      })}
    >
      {children}
    </Pressable>
  );
}
export function Btn({
  title,
  on,
  quiet,
  disabled,
}: {
  title: string;
  on: () => void;
  quiet?: boolean;
  disabled?: boolean;
}) {
  return (
    <Tap
      on={on}
      disabled={disabled}
      solid={!quiet}
      style={{
        backgroundColor: quiet ? c.quiet : c.accent,
        padding: 12,
        minHeight: 52,
      }}
    >
      <T b={700} style={{ color: quiet ? c.ink : c.white }}>
        {title}
      </T>
    </Tap>
  );
}
export function Field({ label, ...props }: TextInputProps & { label: string }) {
  const [focus, set] = useState(false);
  return (
    <View style={{ gap: 8 }}>
      <T b={600}>{label}</T>
      <TextInput
        accessibilityLabel={label}
        placeholderTextColor={c.sub}
        onFocus={() => set(true)}
        onBlur={() => set(false)}
        style={{
          borderWidth: focus ? 2 : 1,
          borderColor: focus ? c.accent : c.border,
          borderRadius: 14,
          minHeight: 54,
          padding: focus ? 13 : 14,
          fontFamily: "m500",
          fontSize: 16,
          color: c.ink,
          backgroundColor: c.white,
        }}
        {...props}
      />
    </View>
  );
}
export function Title({ children }: { children: React.ReactNode }) {
  return (
    <T size={28} b={800}>
      {children}
    </T>
  );
}
export function Photo({ auth = false }: { auth?: boolean }) {
  const d = Math.min(184, Math.floor(useWindowDimensions().width * 0.44));
  return (
    <View
      style={{
        width: d + 8,
        height: d + 20,
        alignSelf: auth ? "center" : "flex-start",
      }}
    >
      <View
        style={{
          position: "absolute",
          width: d,
          height: d,
          borderRadius: d,
          backgroundColor: c.ink,
          top: 16,
          left: 8,
        }}
      />
      <Image
        source={require("../assets/hero.webp")}
        accessibilityLabel="Fabric collection"
        style={{ width: d, height: d, borderRadius: d }}
      />
    </View>
  );
}
const icons = {
  people: [
    "M3 36v-4q0-9 12-9t12 9v4zM22 12a7 7 0 1 1-14 0 7 7 0 1 1 14 0",
    "M28 6a7 7 0 0 1 0 13m2 5q10 0 10 9v3h-8",
  ],
  fabric: [
    "M9 8h23q6 0 6 6v22H10a5 5 0 0 1-5-5V13a5 5 0 0 1 10 0v18a5 5 0 1 1-5-5h5",
    "M22 16h10m-10 5h10m-10 5h6",
  ],
  mill: [
    "M5 36V17l11-7v10l11-7v7l11-7v23H5ZM12 36v-8h6v8",
    "M24 26h3m4 0h2m-9 5h3m4 0h2",
  ],
  request: [
    "M15 8H8v30h27V8h-7M16 5h11v7H16zM14 19h14m-14 6h7",
    "M30 23v10m-5-5h10",
  ],
  inbox: [
    "M4 24l6-15h23l6 15v12H4zM5 24h10l3 5h8l3-5h9",
    "M22 5v14m-5-5 5 5 5-5",
  ],
  profile: [
    "M5 37v-5c0-6 6-9 14-9s14 3 14 9v5zM26 12a7 7 0 1 1-14 0 7 7 0 1 1 14 0",
    "M29 15l4 4 7-9",
  ],
  draft: [
    "M33 10V6H7v32h26V27M13 14h10m-10 6h6",
    "M20 31l2-7L35 11l5 5-13 13zM32 14l5 5",
  ],
};
export function Mark({ name }: { name: keyof typeof icons }) {
  return (
    <Svg width={42} height={42} viewBox="0 0 44 44">
      {icons[name].map((d, i) => (
        <Path
          key={i}
          d={d}
          stroke={i ? c.accent : c.ink}
          strokeWidth={1.9}
          strokeLinecap="round"
          strokeLinejoin="round"
          fill="none"
        />
      ))}
    </Svg>
  );
}
