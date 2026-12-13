import React, { useState } from "react";
import { Image, View } from "react-native";
import { LinearGradient } from "expo-linear-gradient";
import { ArrowUpRight, ChevronRight, MapPin } from "lucide-react-native";
import type { MyQuotationRow, RfqSummary, Page } from "./api";
import type { Nav } from "./Market";
import { Load } from "./data";
import { Tap, T, c, row } from "./ui";

export function SellerDesk({ go, rfq }: Nav) {
  const [mine, select] = useState(false);
  return (
    <>
      <View style={{ backgroundColor: c.active, overflow: "hidden" }}>
        <Image
          source={require("../assets/hero.webp")}
          style={{ position: "absolute", width: "100%", height: "100%" }}
        />
        <LinearGradient
          colors={["#003931", "#003931EB", "#00393129"]}
          start={{ x: 0, y: 0 }}
          end={{ x: 1, y: 0 }}
          style={{ padding: 20, gap: 12 }}
        >
          <T size={11} b={700} style={{ letterSpacing: 2, color: "#CEEBDF" }}>
            SELLER WORKSPACE
          </T>
          <T size={34} style={{ fontFamily: "display", color: c.white }}>
            Buyer network
          </T>
          <Tap
            on={() => go({ name: "Buyers" })}
            style={{
              ...row,
              alignSelf: "flex-start",
              paddingHorizontal: 18,
              borderRadius: 32,
              backgroundColor: c.ivory,
            }}
          >
            <T b={700} size={13}>
              Find buyers
            </T>
            <ArrowUpRight size={18} color={c.ink} />
          </Tap>
        </LinearGradient>
      </View>
      {rfq && (
        <View style={{ backgroundColor: c.white }}>
          <View style={{ ...row, gap: 0 }}>
            {["Open requests", "My quotes"].map((label, i) => (
              <Tap
                key={label}
                selected={mine === !!i}
                on={() => select(!!i)}
                style={{
                  flex: 1,
                  borderBottomWidth: 2,
                  borderRadius: 0,
                  borderColor: mine === !!i ? c.accent : c.line,
                }}
              >
                <T b={700} style={{ color: mine === !!i ? c.accent : c.sub }}>
                  {label}
                </T>
              </Tap>
            ))}
          </View>
          <Load<Page<RfqSummary | MyQuotationRow>>
            url={
              (mine ? "seller/quotations" : "seller/rfqs") +
              "?page=1&pageSize=3"
            }
          >
            {(data) => (
              <>
                <View
                  style={{
                    ...row,
                    justifyContent: "space-between",
                    paddingHorizontal: 18,
                    flexWrap: "wrap",
                  }}
                >
                  <T size={13} style={{ color: c.sub }}>
                    {data.total} {mine ? "quotations" : "buyer requests"}
                  </T>
                  <Tap on={() => go({ name: mine ? "Quotes" : "Requests" })}>
                    <T size={13} b={700} style={{ color: c.accent }}>
                      {mine ? "All quotes" : "All requests"}
                    </T>
                  </Tap>
                </View>
                {!data.items.length && (
                  <View style={{ padding: 20 }}>
                    <T>
                      {mine
                        ? "You haven’t sent a quote yet."
                        : "No open requests right now."}
                    </T>
                  </View>
                )}
                {data.items.map((item) => {
                  const r = "rfq" in item ? item.rfq : item;
                  const price =
                    "rfq" in item
                      ? item.quotation.pricePerUnit
                      : r.targetPricePerUnit;
                  return (
                    <Tap
                      key={r.id}
                      on={() => go({ name: "Request", key: String(r.id) })}
                      style={{
                        alignItems: "stretch",
                        gap: 8,
                        paddingHorizontal: 18,
                        paddingVertical: 16,
                        borderTopWidth: 1,
                        borderColor: c.line,
                        borderRadius: 0,
                      }}
                    >
                      <View style={row}>
                        <View style={{ flex: 1 }}>
                          <T b={800} size={17}>
                            {r.title}
                          </T>
                        </View>
                        <ChevronRight color={c.accent} size={20} />
                      </View>
                      <View style={{ ...row, flexWrap: "wrap" }}>
                        <T b={700} style={{ color: c.active }}>
                          {r.quantity.toLocaleString("en-IN")}{" "}
                          {r.unit === "Metre" ? "m" : r.unit}
                        </T>
                        <MapPin size={14} color={c.sub} />
                        <T size={13} style={{ color: c.sub }}>
                          {r.deliveryCity}
                        </T>
                      </View>
                      <View
                        style={{
                          ...row,
                          justifyContent: "space-between",
                          flexWrap: "wrap",
                        }}
                      >
                        <T size={12} style={{ color: c.sub }}>
                          {mine
                            ? r.status
                            : "Closes " +
                              new Date(r.expiresAt).toLocaleDateString(
                                "en-IN",
                                { day: "numeric", month: "short" },
                              )}
                          {price
                            ? " · " +
                              (mine ? "Quoted" : "Target") +
                              " ₹" +
                              price +
                              "/" +
                              r.unit
                            : ""}
                        </T>
                        <View
                          style={{
                            backgroundColor: c.tint,
                            borderRadius: 20,
                            paddingHorizontal: 12,
                            paddingVertical: 5,
                          }}
                        >
                          <T size={12} b={700} style={{ color: c.active }}>
                            {"rfq" in item
                              ? item.quotation.status
                              : r.iHaveQuoted
                                ? "View quote"
                                : "Quote now"}
                          </T>
                        </View>
                      </View>
                    </Tap>
                  );
                })}
              </>
            )}
          </Load>
        </View>
      )}
    </>
  );
}
