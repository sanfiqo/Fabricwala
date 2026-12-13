# Fabricwala mobile · Expo SDK 55

Use Node 22.13+ and the repository checkout. Shared TypeScript contracts come from client/src/api/types.ts. No client build is required.

1. In mobile, run `npm ci`.
2. Set `EXPO_PUBLIC_API_URL=https://your-api-host` in mobile/.env.local to the actual reachable HTTPS origin. Omit the trailing /api/v1 path. This is a public build variable. Never supply credentials here.
3. Run `npm start -- --clear` and open on an SDK 55-compatible device or development build. On web, leave the variable unset when proxying /api/v1 to the API on the same origin.
4. Use a configured SMS provider or a development OTP server. The server must issue cookies and allow the app to fetch the CSRF token. Cookie persistence and challenge exchange require device verification.
5. Use approved buyer and supplier accounts and enable Rfq on a test server for the request flow. Admin MFA and moderation stay in the web workspace.

Run `npm run typecheck` and `npx expo export` for static and bundling checks. Signing, native binaries and store submission are separate.

## Review

The screenshots in ../docs/mobile-preview show the web target at 390 × 844 using test sessions and a populated fixture catalogue on home. The app has no embedded test accounts or fallback catalogue.
