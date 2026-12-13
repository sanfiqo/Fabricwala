import React, { useState } from "react";
import { View } from "react-native";
import { randomUUID } from "expo-crypto";
import { api, Page } from "./api";
import { Load, useAction } from "./data";
import { Btn, T, Title, Tap, Field, c } from "./ui";
import type { Nav, Route } from "./Market";
type Summary = {
  id: number;
  productTitle: string;
  status: string;
  version: number;
};
type Detail = {
  request: Summary;
  history: {
    status: string;
    note?: string;
    trackingReference?: string;
    createdAtUtc: string;
  }[];
};
type Props = Nav & { route: Route };
const supplier: Record<string, string[]> = {
  Requested: ["Accepted", "Rejected"],
  RevisionRequested: ["Accepted", "Rejected"],
  Accepted: ["Dispatched"],
};
const buyer: Record<string, string[]> = {
  Requested: ["Cancelled"],
  Accepted: ["Cancelled"],
  RevisionRequested: ["Cancelled"],
  Dispatched: ["Approved", "RevisionRequested"],
};
const names: Record<string, string> = {
  Accepted: "Accept",
  Rejected: "Reject",
  Cancelled: "Cancel request",
  Dispatched: "Mark dispatched",
  Approved: "Approve sample",
  RevisionRequested: "Request revision",
};
const label = (s: string) => s.replace(/([a-z])([A-Z])/g, "$1 $2");
export function Samples({ route, seller, go }: Props) {
  const [page, turn] = useState(1),
    [note, set] = useState(""),
    [key] = useState(() => randomUUID());
  const { run, busy, feedback } = useAction();
  if (route.name === "SampleForm" && !seller)
    return (
      <>
        <Title>Request sample</Title>
        <T b={700}>{route.q}</T>
        <Field
          label="Colour, size and other details"
          multiline
          maxLength={1000}
          value={note}
          onChangeText={set}
        />
        <T>
          Confirm delivery and charges with the supplier. This request does not
          place an order.
        </T>
        {feedback}
        <Btn
          title="Send request"
          disabled={busy}
          on={() =>
            run(async () => {
              const d = await api<Detail>("sample-requests", {
                productId: Number(route.key),
                requestKey: key,
                note,
              });
              go({ name: "Sample", key: String(d.request.id) });
            })
          }
        />
      </>
    );
  if (route.name === "Sample")
    return (
      <Load<Detail> url={"sample-requests/" + route.key}>
        {(d) => <Timeline detail={d} seller={seller} go={go} />}
      </Load>
    );
  return (
    <>
      <Title>Sample requests</Title>
      <Load<Page<Summary>>
        url={"sample-requests?page=" + page + "&pageSize=20"}
      >
        {(d) => (
          <>
            {!d.items.length && <T>No sample requests yet.</T>}
            {d.items.map((s) => (
              <Tap
                key={s.id}
                style={{ alignItems: "flex-start", gap: 4 }}
                on={() => go({ name: "Sample", key: String(s.id) })}
              >
                <T b={700}>{s.productTitle}</T>
                <T style={{ color: c.accent }}>
                  #{s.id} · {label(s.status)}
                </T>
              </Tap>
            ))}
            {page > 1 && (
              <Btn quiet title="Previous" on={() => turn(page - 1)} />
            )}
            {page * d.pageSize < d.total && (
              <Btn quiet title="Next" on={() => turn(page + 1)} />
            )}
          </>
        )}
      </Load>
    </>
  );
}
function Timeline({
  detail,
  seller,
  go,
}: {
  detail: Detail;
  seller: boolean;
  go: Nav["go"];
}) {
  const [d, update] = useState(detail),
    [note, set] = useState(""),
    [tracking, track] = useState(""),
    [action, pick] = useState("");
  const r = d.request,
    actions = (seller ? supplier : buyer)[r.status] || [],
    reason = ["Rejected", "RevisionRequested"].includes(action);
  const { busy, run, feedback } = useAction();
  return (
    <>
      <Title>{r.productTitle}</Title>
      <T b={700}>
        Sample #{r.id} · {label(r.status)}
      </T>
      {d.history.map((h, i) => (
        <View
          key={i}
          style={{
            gap: 4,
            borderLeftWidth: 2,
            borderColor: c.accent,
            paddingLeft: 12,
          }}
        >
          <T b={700}>{label(h.status)}</T>
          <T size={12}>{new Date(h.createdAtUtc).toLocaleString("en-IN")}</T>
          {h.note ? <T>{h.note}</T> : null}
          {h.trackingReference ? <T>Tracking · {h.trackingReference}</T> : null}
        </View>
      ))}
      {!action ? (
        actions.map((a, i) => (
          <Btn
            key={a}
            quiet={i > 0 || a === "Cancelled"}
            title={names[a]}
            on={() => pick(a)}
          />
        ))
      ) : (
        <>
          <Field
            label={reason ? "Reason (required)" : "Note (optional)"}
            multiline
            value={note}
            maxLength={1000}
            onChangeText={set}
          />
          {action === "Dispatched" && (
            <Field
              label="Tracking reference"
              value={tracking}
              maxLength={120}
              onChangeText={track}
            />
          )}
          <Btn
            title={"Confirm · " + names[action]}
            disabled={busy || (reason && !note.trim())}
            on={() =>
              run(async () => {
                const result = await api<Detail>(
                  "sample-requests/" +
                    r.id +
                    (seller ? "/respond" : "/decisions"),
                  {
                    expectedVersion: r.version,
                    status: action,
                    note,
                    trackingReference:
                      action === "Dispatched" ? tracking : undefined,
                  },
                );
                update(result);
                set("");
                track("");
                pick("");
              })
            }
          />
          <Btn title="Go back" quiet disabled={busy} on={() => pick("")} />
        </>
      )}
      {feedback}
      <Btn
        quiet
        title="Refresh status"
        disabled={busy}
        on={() => go({ name: "Sample", key: String(r.id) })}
      />
      <Btn quiet title="All samples" on={() => go({ name: "Samples" })} />
    </>
  );
}
