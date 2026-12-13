import React, { useState, useEffect } from "react";
import { View } from "react-native";
import { T, Title, Btn, Photo, Field, c, Tap, row } from "./ui";
import { api, Me } from "./api";
import { Load, useAction } from "./data";
type Props = { login: (m: Me) => void };
export function Auth({ login }: Props) {
  const [phone, set] = useState(""),
    [sent, send] = useState(false),
    [code, enter] = useState(""),
    [seconds, tick] = useState(0);
  const { busy, run, feedback } = useAction();
  useEffect(() => {
    if (seconds) {
      const id = setTimeout(() => tick(seconds - 1), 1000);
      return () => clearTimeout(id);
    }
  }, [seconds]);
  const phoneNumber = "+91" + phone;
  const request = () =>
    run(async () => {
      await api("auth/otp/request", { phoneNumber });
      send(true);
      enter("");
      tick(60);
    });
  return (
    <>
      <Photo auth />
      <Title>{sent ? "Check your messages" : "Source fabric together."}</Title>
      <T style={{ color: c.sub }}>
        {sent
          ? "Enter the six-digit code sent to +91 " + phone + "."
          : "Sign in or create a Fabricwala business account with your mobile number."}
      </T>
      {sent ? (
        <Field
          label="Verification code"
          keyboardType="number-pad"
          autoComplete="one-time-code"
          value={code}
          maxLength={6}
          onChangeText={(v) => enter(v.replace(/\D/g, ""))}
        />
      ) : (
        <Field
          label="Mobile number  ·  India (+91)"
          keyboardType="phone-pad"
          autoComplete="tel-national"
          placeholder="10-digit number"
          value={phone}
          onChangeText={(v) =>
            set(
              v
                .replace(/\D/g, "")
                .replace(/^91(?=\d{10}$)/, "")
                .slice(0, 10),
            )
          }
        />
      )}
      {feedback}
      <Btn
        title={sent ? "Verify code" : "Send code"}
        disabled={
          busy || (sent ? code.length !== 6 : !/^([6-9]\d{9})$/.test(phone))
        }
        on={
          sent
            ? () =>
                run(async () =>
                  login(
                    await api<Me>("auth/otp/verify", { phoneNumber, code }),
                  ),
                )
            : request
        }
      />
      {sent && (
        <View
          style={{ ...row, justifyContent: "space-between", flexWrap: "wrap" }}
        >
          <Tap
            disabled={busy}
            on={() => {
              send(false);
              enter("");
              run(async () => {});
            }}
          >
            <T>Change number</T>
          </Tap>
          <Tap disabled={busy || seconds > 0} on={request}>
            <T>{seconds ? "Resend in " + seconds + "s" : "Resend code"}</T>
          </Tap>
        </View>
      )}
    </>
  );
}
type Kind = { businessKind: string; name: string };
export function Account({
  me,
  login,
  logout,
}: Props & { me: Me; logout: () => void }) {
  const [kind, choose] = useState(""),
    [name, set] = useState(""),
    [pin, pincode] = useState(""),
    [created, done] = useState(false);
  const { busy, run, feedback } = useAction();
  const b = me.business;
  async function refresh() {
    login(await api<Me>("auth/refresh", undefined, "POST"));
  }
  return (
    <>
      <Title>{b?.displayName || "Business account"}</Title>
      <T>{me.phone}</T>
      {me.roles.includes("Admin") || !me.roles.length ? (
        <T>
          Continue in the web workspace for administrator access and additional
          verification.
        </T>
      ) : b || created ? (
        <>
          <T b={700}>{b?.verificationStatus || "Submitted for review"}</T>
          <T>{b?.rejectionNote || b?.type}</T>
          <Btn
            quiet
            title="Check approval"
            disabled={busy}
            on={() => run(refresh)}
          />
        </>
      ) : (
        <>
          <T b={700}>Choose your business</T>
          <Load<Kind[]> url="businesses/onboarding/business-kinds">
            {(items) => (
              <View style={{ ...row, flexWrap: "wrap" }}>
                {items.map((k) => (
                  <Tap
                    key={k.businessKind}
                    selected={kind === k.businessKind}
                    style={{
                      backgroundColor:
                        kind === k.businessKind ? c.tint : c.quiet,
                      paddingHorizontal: 12,
                    }}
                    on={() => choose(k.businessKind)}
                  >
                    <T>
                      {kind === k.businessKind ? "✓ " : ""}
                      {k.name}
                    </T>
                  </Tap>
                ))}
              </View>
            )}
          </Load>
          <Field label="Business name" value={name} onChangeText={set} />
          <Field
            label="Pincode"
            value={pin}
            keyboardType="number-pad"
            maxLength={6}
            onChangeText={pincode}
          />
          <Btn
            title="Submit for approval"
            disabled={busy || !kind || !name.trim() || !/^\d{6}$/.test(pin)}
            on={() =>
              run(async () => {
                await api("businesses", {
                  businessKind: kind,
                  legalName: name.trim(),
                  displayName: name.trim(),
                  pincode: pin,
                  phone: me.phone,
                });
                done(true);
                await refresh();
              })
            }
          />
        </>
      )}
      {feedback}
      <Btn
        quiet
        disabled={busy}
        title="Sign out"
        on={() =>
          run(async () => {
            await api("auth/logout", undefined, "POST");
            logout();
          })
        }
      />
    </>
  );
}
