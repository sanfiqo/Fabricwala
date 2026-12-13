import React, { useState } from "react";
import { View } from "react-native";
import { Load, useAction } from "./data";
import { api, MyQuotationRow, Page, RfqDetail, RfqSummary } from "./api";
import { T, Title, Tap, Btn, Field, c, row } from "./ui";
import { money, Nav, Route } from "./Market";
type Props = Nav & { route: Route };
export function Requests(props: Props) {
  const { route, go, seller } = props,
    [page, set] = useState(1);
  const base = seller ? "seller/rfqs" : "rfqs";
  if (route.name === "New") return <Compose {...props} />;
  if (route.name === "Request")
    return (
      <Load<RfqDetail> url={base + "/" + route.key}>
        {(d) =>
          d.summary.status === "Draft" ? (
            <Compose {...props} draft={d} />
          ) : (
            <Detail {...props} data={d} />
          )
        }
      </Load>
    );
  const drafts = route.name === "Drafts",
    mine = route.name === "Quotes";
  return (
    <>
      <Title>
        {mine
          ? "My quotes"
          : drafts
            ? "Drafts"
            : seller
              ? "Buyer requests"
              : "My requests"}
      </Title>
      {!seller && <Btn title="Post a request" on={() => go({ name: "New" })} />}
      <Load<Page<RfqSummary | MyQuotationRow>>
        url={
          (mine ? "seller/quotations" : base) +
          "?page=" +
          page +
          "&pageSize=20" +
          (drafts ? "&status=Draft" : "")
        }
      >
        {(data) => (
          <>
            {!data.items.length && <T>Nothing here yet.</T>}
            {data.items.map((item) => {
              const r = "rfq" in item ? item.rfq : item;
              return (
                <Tap
                  key={r.id}
                  style={{
                    alignItems: "flex-start",
                    gap: 4,
                    paddingVertical: 8,
                  }}
                  on={() => go({ name: "Request", key: String(r.id) })}
                >
                  <T b={700} size={17}>
                    {r.title}
                  </T>
                  <T>
                    {r.quantity} {r.unit} · {r.deliveryCity} · {r.status}
                  </T>
                  <T style={{ color: c.accent }}>
                    {"rfq" in item
                      ? item.quotation.status
                      : r.quotationCount + " quotes"}
                  </T>
                </Tap>
              );
            })}
            {page > 1 && (
              <Btn quiet title="Previous" on={() => set(page - 1)} />
            )}
            {page * data.pageSize < data.total && (
              <Btn quiet title="Next" on={() => set(page + 1)} />
            )}
          </>
        )}
      </Load>
    </>
  );
}
function Compose({ draft, route, go }: Props & { draft?: RfqDetail }) {
  const r = draft?.summary;
  const [title, set] = useState(r?.title || route.q || ""),
    [qty, amount] = useState(r ? String(r.quantity) : ""),
    [pin, pincode] = useState(draft?.draftDeliveryPincode || ""),
    [notes, write] = useState(draft?.description || ""),
    [unit, select] = useState(r?.unit || "Metre");
  const { run, busy, feedback } = useAction();
  function save(publish: boolean) {
    run(async () => {
      const path = r
        ? "rfqs/drafts/" + r.id + (publish ? "/publish" : "")
        : publish
          ? "rfqs"
          : "rfqs/drafts";
      const result = await api<RfqDetail>(
        path,
        {
          title: title.trim(),
          quantity: Number(qty),
          unit,
          deliveryPincode: pin,
          description: notes,
          expiresInDays: draft?.draftExpiresInDays ?? 14,
          categoryId: r?.categoryId,
          targetPricePerUnit: r?.targetPricePerUnit,
          neededBy: draft?.neededBy,
        },
        r && !publish ? "PUT" : "POST",
      );
      go({ name: "Request", key: String(result.summary.id) });
    });
  }
  const invalid =
    busy ||
    !title.trim() ||
    !Number.isInteger(+qty) ||
    +qty <= 0 ||
    !/^\d{6}$/.test(pin);
  return (
    <>
      <Title>{r ? "Edit draft" : "Request a quote"}</Title>
      <Field
        label="Fabric required"
        value={title}
        onChangeText={set}
        placeholder="e.g. Indigo cotton twill"
      />
      <Field
        label="Quantity"
        keyboardType="numeric"
        value={qty}
        onChangeText={amount}
      />
      <View style={{ ...row, flexWrap: "wrap" }}>
        {["Metre", "Piece", "Set", "Kg"].map((u) => (
          <Tap
            key={u}
            selected={u === unit}
            style={{
              backgroundColor: u === unit ? c.tint : c.quiet,
              paddingHorizontal: 10,
            }}
            on={() => select(u)}
          >
            <T>
              {unit === u ? "✓ " : ""}
              {u}
            </T>
          </Tap>
        ))}
      </View>
      <Field
        label="Delivery pincode"
        value={pin}
        maxLength={6}
        keyboardType="number-pad"
        onChangeText={pincode}
      />
      <Field
        label="Specifications (optional)"
        multiline
        value={notes}
        onChangeText={write}
      />
      <T>
        Publishing makes this visible to approved suppliers for{" "}
        {draft?.draftExpiresInDays ?? 14} days. Leave contact details out.
      </T>
      {feedback}
      <Btn title="Publish request" disabled={invalid} on={() => save(true)} />
      <Btn title="Save draft" quiet disabled={invalid} on={() => save(false)} />
    </>
  );
}
function Detail({ data, seller }: Props & { data: RfqDetail }) {
  const [d, update] = useState(data),
    r = d.summary,
    mine = d.quotations.find((q) => q.isMine);
  const [price, set] = useState(String(mine?.pricePerUnit ?? "")),
    [days, lead] = useState(String(mine?.leadTimeDays ?? "")),
    [confirm, ask] = useState<number>();
  const { busy, run, feedback } = useAction();
  return (
    <>
      <Title>{r.title}</Title>
      <T>
        {r.quantity} {r.unit} · {r.deliveryCity} · {r.status}
      </T>
      <T>{d.description}</T>
      {d.buyerContact && (
        <T>
          {d.buyerContact.name} · {d.buyerContact.phone}
        </T>
      )}
      {d.quotations.map((q) => (
        <View key={q.id} style={{ gap: 8 }}>
          <T b={700}>
            {q.sellerName} · {q.status}
          </T>
          <T>
            {money(q.pricePerUnit)} / {r.unit} · {q.quantity} units ·{" "}
            {q.leadTimeDays} days
          </T>
          <T b={700}>Total {money(q.total)}</T>
          {q.note && <T>{q.note}</T>}
          {q.contact && <T>{q.contact.phone}</T>}
          {!seller &&
            r.status === "Open" &&
            q.status === "Submitted" &&
            (confirm === q.id ? (
              <>
                <T>
                  Accepting shares phone numbers with this supplier and closes
                  other offers. No payment is taken.
                </T>
                <Btn
                  disabled={busy}
                  title="Confirm acceptance"
                  on={() =>
                    run(async () =>
                      update(
                        await api<RfqDetail>(
                          "rfqs/" + r.id + "/quotations/" + q.id + "/accept",
                          undefined,
                          "POST",
                        ),
                      ),
                    )
                  }
                />
                <Btn quiet title="Go back" on={() => ask(undefined)} />
              </>
            ) : (
              <Btn title="Review offer" on={() => ask(q.id)} />
            ))}
        </View>
      ))}
      {seller && r.status === "Open" ? (
        <>
          <Field
            label={"Price per " + r.unit + " (₹)"}
            keyboardType="decimal-pad"
            value={price}
            onChangeText={set}
          />
          <Field
            label="Lead time (days)"
            keyboardType="number-pad"
            value={days}
            onChangeText={lead}
          />
          <Btn
            title={mine ? "Update quote" : "Submit quote"}
            disabled={
              busy || !(+price > 0) || !(+days > 0) || !Number.isInteger(+days)
            }
            on={() =>
              run(async () =>
                update(
                  await api<RfqDetail>(
                    "seller/rfqs/" + r.id + "/quotation",
                    {
                      quantity: mine?.quantity ?? r.quantity,
                      pricePerUnit: +price,
                      leadTimeDays: +days,
                      note: mine?.note,
                    },
                    "PUT",
                  ),
                ),
              )
            }
          />
        </>
      ) : (
        !d.quotations.length && <T>No quotes received.</T>
      )}
      {feedback}
    </>
  );
}
