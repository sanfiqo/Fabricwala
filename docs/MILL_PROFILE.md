# Mill profile (P15.3)

Spec: `docs/ui-v3/27-SUPPLIER-PROFILE-SPEC.md` (FM-301, FM-302, FM-308).

## Routes
- `GET /api/v1/seller/profile` (Manufacturer): the mill's profile, the verification list and the profile strength meter. Works before approval.
- `PUT /api/v1/seller/profile` (Manufacturer): replaces every field; null clears one. Fields: `about` (up to 2,000), `yearEstablished` (1800 to this year), `monthlyCapacity` with `capacityUnit` (both or neither; Metre, Kg, Piece or Set; never assumed), `leadTimeDays` (1 to 365), `machineCount`, `certificates` (OekoTex, Iso, Gots).
- `GET /api/v1/storefronts/{businessId}` (public) now also returns `profile` (with `metrics`) and `verification`.

## Table
`MillProfiles`: one row per business (`BusinessId` is the key and a foreign key to `Businesses`), `CreatedAtUtc`/`UpdatedAtUtc`. Migration `AddMillProfiles`.

## Computed figures (never typed in)
| Figure | Rule |
|---|---|
| min order | lowest MOQ of the mill's active products, with that product's unit |
| response rate | paid orders of the last 90 days that are decided: answered (accepted or rejected) / (answered + cancelled before acceptance) |
| reply time | median hours from placing to acceptance, same orders |
| repeat buyers | share of buyers with 2+ accepted orders in the last 365 days |

Each rate is null (not 0) until there are at least 3 orders or buyers behind it.

## Verification list
Status is `Verified` (with `checkedAt`), `SelfDeclared` or `NotProvided`. Verified needs a stored admin check:
- **Gst**: Verified when the business was approved by an admin (approver and date stored) with a GSTIN and a GST document on file; `checkedAt` is the approval date. GSTIN without that is SelfDeclared.
- **Address**: SelfDeclared when a pickup address exists. No address check record exists yet.
- **FactoryVideo**: NotProvided (gallery not built).
- **OekoTex, Iso, Gots**: SelfDeclared when the mill lists them.

Per-document check records (type, document, checked by, checked at, expiry) are P15.2 (needs owner approval); until then nothing but GST can be Verified.

## Strength meter
The 10 items of spec 27, 10% each. `available: false` marks items whose feature is not built yet (logo and cover, trade terms, verified address, factory video, factory photos), so today the maximum is 50%.
