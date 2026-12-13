# Fabricwala mobile · MOB-01

- Added mobile/App.tsx, src/{Auth,Market,Requests,api,data,ui}, Expo configuration and existing Fabricwala textile photography. Web screens and backend unchanged.
- Applied the Master and High-Key White corrections over V2. White home shell on 5dp side gutters (3dp below 360), Manrope, #006B63 (Fabricwala Deep Teal), custom duotone actions, safe areas and scalable hero. Large text stacks the hero.
- Home offers fabrics, suppliers, role-specific RFQ actions and business access. Sellers also get buyers. Search defaults to fabrics and can target suppliers or eligible buyers. Directory search is separate. No GPS, simulated location or fabricated notification dot.
- TypeScript and Expo Android, iOS and web exports checked. Chromium sign-in and home checked at 320, 360, 390, 430px. Screenshots in mobile-preview.
- Local .NET fixture passed supplier lookup, draft, publish, quote and award with test identities. OTP and catalogue responses simulated. No live SMS, registration, notification delivery or native-device validation.
- Next verify HTTPS cookies, SMS and onboarding on Android and iOS, then populated catalogue and notifications. Admin uses web.
- MOB-02 home previews use a populated test catalogue. Checked category and scoped search for both roles at 390px and captured widths 320, 360, 390 and 430. Earlier authentication screenshots predate the teal update.

## MOB-03 · Mobile home refresh

The new home replaces the circular hero and raised edges with full-width brocade photography inside the content area. Deep Teal, Manrope and existing API routes remain. DM Serif Display is confined to hero copy. The woven mark is a design proposal. Search scope stays behind the sliders. Buyers post requirements and reopen drafts, sellers browse requests and quotes. Repeated destinations remain in navigation. With RFQ disabled the banner opens discovery and hides RFQ actions. The home screenshots show Expo web with test data. Physical device and production checks are pending.
