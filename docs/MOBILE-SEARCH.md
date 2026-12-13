# MOB-06 · Sourcing search

Keep home uncluttered. Expose advanced search from its scope selector and search results. Buyers can search fabrics and suppliers. Approved sellers can also search buyers. Preserve the current search on detail return.

Search the API after a short typing pause. Use named removable criteria, a filter draft with explicit apply and cancel, live catalogue counts, sorting, pagination and helpful recovery. Validate price and minimum order limits before submitting. Use server-provided categories, variants and locations. Reuse account-scoped saved fabric searches. Do not imply directory searches can be saved by the catalogue API.

Check combined queries, reset, empty results, role boundaries, saved search round trips and pagination. Test API requests independently of visual polish.

## Verification

From mobile run `npm run typecheck` and `npx expo export`. From the repository root run `CHROME_PATH=/path/to/chromium node mobile/scripts/search-smoke.cjs` with the client Playwright dependency installed. The browser intercepts all traffic with fixtures. The separate SavedSearchHttpTests uses the .NET test host for account isolation and persistence checks.
