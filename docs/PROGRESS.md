2026-11-12 | P1.1 | done | build passed; 0 tests discovered (test project had no tests yet)
2026-11-12 | P1.2 | done | build passed; 4 tests passed
2026-11-12 | P1.3 | done | build passed; 4 tests passed
2026-11-12 | P1.4 | done | build passed; 4 tests passed
2026-11-12 | P1.5 | done | build passed; 4 tests passed
2026-11-13 | P1.6 | done | build passed; 4 tests passed
2026-11-13 | P1.7 | done | build passed; 4 tests passed
2026-11-13 | P1.8 | done | build passed; 4 tests passed; migration/database apply not run (no configured local MySQL secret)
2026-11-13 | P1.9 | done | build passed; 6 tests passed; service flow and five-attempt lock covered without MySQL host
2026-11-13 | P1.10 | done | pending restore/build validation; database migration/apply skipped without MySQL secret
2026-11-13 | P2.1 | done | build passed; 6 tests passed
2026-11-13 | P2.2 | done | build passed; 6 tests passed
2026-11-13 | P2.3 | blocked | build passed; 6 tests passed; EF model added, migration tooling not configured
2026-11-13 | P2.4 | done | build passed; 6 tests passed
2026-11-13 | P2.5 | done | build passed; 6 tests passed
2026-11-13 | P2.6 | done | build passed; 6 tests passed
2026-11-13 | P2.7 | done | build passed; 6 tests passed
2026-11-13 | P2.8 | done | build passed; 6 tests passed
2026-11-13 | P2.9 | done | build passed; 6 tests passed
2026-11-13 | P2.10 | done | build passed; 8 tests passed
2026-11-13 | P3.1 | done | build passed; 8 tests passed
2026-11-13 | P3.2 | done | build passed; 8 tests passed
2026-11-13 | P3.3 | done | build passed; 8 tests passed
2026-11-13 | P3.4 | done | build passed; 9 tests passed
2026-11-13 | P3.6 | done | build passed; 9 tests passed
2026-11-13 | P3.7 | done | build passed; 9 tests passed
2026-11-13 | P3.5 | done | build passed; 10 tests passed
2026-11-13 | P3.8 | done | build passed; 10 tests passed
2026-11-13 | P4.1 | done | build passed; 10 tests passed
2026-11-13 | P4.3 | done | build passed; 11 tests passed
2026-11-13 | P4.8 | done | build passed; 11 tests passed
2026-11-13 | P5.1 | done | build passed; 11 tests passed
2026-11-13 | P5.2 | done | build passed; 12 tests passed
2026-11-13 | P4.7 | done | build passed; 12 tests passed

Handover: Phase 1 complete. Phase 2 complete except P2.3 migration tooling block. Phase 3 complete. Phase 4 has P4.1, P4.3, P4.7, P4.8; P4.2/P4.4/P4.5/P4.6 remain. Phase 5 has P5.1/P5.2; P5.9 is blocked for accounts and P5.3-P5.8 remain. Phases 6-7 remain. Untracked docs/ARCHITECTURE.md is preserved from earlier work.
2026-11-13 | P2.3 | blocked | migrations generated; DB update blocked by MySQL TLS credential authentication; 12 tests passed
2026-11-13 | P3.8 | done | split Identity/Businesses/Catalogue/Checkout/Payments tests; slab selection and price tamper coverage added; 14 tests passed
2026-11-13 | P4.2 | done | EF cart service/API with business isolation; AddCart migration generated; 15 tests passed
2026-11-13 | P4.4-P4.6 | done | EF retailer/seller order APIs, shipment status model and isolation tests; migration generated; 16 tests passed
2026-11-13 | Contract alignment | done | enum-string JSON, auth csrf/me contract, cart totals view, seller detail endpoints and architecture update; 16 tests passed
2026-11-13 | P5.3-P5.6 | done | payout, settlement, refund, invoice EF services and finance migration; 16 tests passed
2026-11-13 | P5.7-P5.8 | done | EF audit interceptor, auth/search rate-limit policies and frontend-origin CORS; 16 tests passed
2026-11-13 | P7.1-P7.6 | done | backend EF foundations and endpoints for RFQ, disputes, reviews, favourites, group buys and logistics; 17 tests passed
2026-11-13 | Config | done | Development-only appsettings.Local.json support; all EF contexts use ConnectionStrings:TextileConnect; 17 tests passed
2026-11-13 | P2.3 | done | Applied Identity and Marketplace migrations, repaired PlatformSettings table, seeded States=1/Cities=12/Categories=8/PlatformSettings=4/Roles=3; API health 200; 17 tests passed
2026-11-13 | Contract products | done | Public product paging/detail and seller routes now use EF and current-business isolation; build passed; 17 tests passed
2026-11-13 | Contract orders/checkout | partial | Added retailer order detail/confirm, seller accept/reject/dispatch aliases, EF checkout split and OrderItems migration; build and 17 tests passed; full MySQL checkout flow still pending product/admin setup
2026-11-13 | Contract payments | partial | Added authenticated payment-order endpoint with Development fake gateway and retailer-order isolation; build and 17 tests passed; webhook/admin settings/shipping/document DTOs remain
2026-11-13 | P1.6 | done | Added Development-only configurable Bootstrap:AdminPhones promotion; build passed; 17 tests passed
2026-11-13 | P2.3 | done | Dropped textileconnect_dev and reapplied all Identity/Marketplace migrations from zero; original PlatformSettings migration worked, repair migration removed; seeds logged States=1/Cities=12/Categories=8/PlatformSettings=4
2026-11-13 | Contract admin/docs | partial | Added EF-backed admin settings and shipping CRUD plus private business-document upload route; build passed; 17 tests passed; signed document download and exact frontend shipping IDs remain
2026-11-13 | P5.10 | done | Added payment webhook completion, private document download, validated shipping DTOs/city references, full-flow integration coverage; 63 tests passed
2026-11-13 | Clean MySQL verification | done | Dropped textileconnect_dev, applied both migration chains from zero, original PlatformSettings migration succeeded, seeds: States=1/Cities=12/Categories=8/PlatformSettings=4; API health 200
2026-11-13 | Real flow fixes | partial | Added environment-over-local precedence, approved-business claim, approval role assignment, and product variant/slab persistence; build passed; 63 tests passed; full flow still blocked by invalid local HMAC lengths
2026-11-14 | P-NIGHT B4.2 | done | landed-cost quote service; 119 tests passed
2026-11-14 | P-NIGHT B5 | done | cart tier pricing, GST fix, add-more savings; 129 tests passed
2026-11-14 | P-NIGHT B6 | done | idempotent checkout + payments + webhook; 137 tests passed
2026-11-14 | P-NIGHT B7 | done | retailer order groups, timeline, confirm delivery; 140 tests passed
2026-11-14 | P-NIGHT B8 | done | seller order tabs/actions, expiry + refund with fake clock; 146 tests passed
2026-11-14 | P-NIGHT B9 | done | seller products: list/filters, draft/publish, edit, toggle, admin hold; 150 tests passed
2026-11-14 | P-NIGHT B10 | done | payouts: hold, 7-day/delivery release, claim hold, summary + CSV; 155 tests passed
2026-11-14 | P-NIGHT B11 | done | Seller dashboard with real counts, 6-month chart, low stock and best sellers; 156 tests passed
2026-11-14 | P-NIGHT B12 | done | Notifications paged list, unread filter/count, read one, read all; 157 tests passed
2026-11-14 | P-NIGHT B13 | done | Problem reports with reason, pieces, 3 photos, payout hold and admin decision; 160 tests passed
2026-11-14 | P-NIGHT B14 | done | Account profile, language en/hi and address book CRUD; 163 tests passed
2026-11-14 | P-NIGHT B15 | done | Admin home stats for today, 7 and 30 days with decision counts; 164 tests passed
2026-11-14 | P-NIGHT C1-C3 | done | FullJourney + expired-acceptance refund + problem-report payout hold over HTTP; 167 tests passed
2026-11-14 | P-NIGHT D1 | done | OpenAPI export to docs/openapi.json with drift check; 168 tests passed
2026-11-14 | P-NIGHT D2 | done | Development-only design seed with demo businesses, products and users; 170 tests passed
2026-11-14 | P-NIGHT D3 | done | docs/RUN_LOCAL.md (secret names only); MySQL start and migrations not verified here
2026-11-14 | P-NIGHT D4 | done | Development-only CORS for the Vite dev server and LAN, strict outside Development; 189 tests passed
2026-11-14 | P-NIGHT E1 | done | Admin lists: orders, claims with photos, sellers, retailers, products, payouts, commission; 194 tests passed
2026-11-14 | P-NIGHT E2 | done | Saved products, order rating, invoice list, pincode check and reorder; 199 tests passed
2026-11-16 | FE-REQ 1-2 | done | GET /states and GET /cities?stateId= added; Development OTP IP limits raised to 200 per 15 min and 1000 per day (per-number 3 per 15 min and 10 per day stay)
2026-11-16 | FE-REQ 3 | done | Business OwnerName (signup, profile, admin review) with migration NightOwnerName; docType upload already existed as a query value, now documented and tested; 203 tests expected
2026-11-16 | FE-REQ 4 | done | Retry-After header (seconds) on every 429: OTP request uses the exact wait from the sliding windows, auth and search limiters use the limiter's reset time; tests added
2026-11-16 | FE-REQ 5 | done | Order list rows (retailer, seller and admin orders) now include items (OrderItemResponse, same shape as the detail); 207 tests passed
2026-11-16 | FE-REQ 6 | done | Product photo upload: POST/DELETE /seller/products/{id}/media, media list in the seller product detail, owner can open draft photos; 210 tests passed
2026-11-16 | FE-REQ 7 | done | Cart groups get sellerCity and arrivesBy, seller dashboard gets rating and ratingCount, product search gets a season filter; 211 tests passed
2026-11-17 | F0.1-F0.4 | done | Real test count 211 (218 with the new guard tests), all green; startup guard for development adapters outside Development; controllers removed; Razorpay gateway reads the documented Payments:Razorpay:* keys (old Razorpay:* still accepted); ARCHITECTURE.md and AGENTS.md corrected
2026-11-17 | F1.1-F1.7 | code done | 32 foreign keys + orphan check SQL, timestamps on 9 tables, status constants with unknown-status guard, webhook events table, 8 hot-query indexes; 4 migrations (AddForeignKeys, AddTimestamps, AddPaymentWebhookEvents, AddHotQueryIndexes) NOT yet applied to MySQL; 234 tests
2026-11-17 | F2.1-F2.4 | code done | MySQL test category (16 tests, skipped until a server is configured), concurrency test, CI workflow, TESTING.md, vulnerable crypto packages pinned; 235 passed + 17 skipped; MySQL suite and CI not yet run
2026-11-17 | F4.2-F4.5 | done | one seller-order state machine and no seller-set delivery; GSTIN check character; settlement rules documented and tested; audit log rebuilt (admin writes by middleware, money events in the same save); F4.1 waits for the PDF library decision; 357 passed + 17 skipped (MySQL)
2026-11-17 | F5.1-F5.5 | code done | stored popularity counter, full-text word search with safe fallback, filter counts endpoint, square WebP photo copies with srcSet and blur preview, benchmark harness; 6 new migrations since F4 (UnitsSold, FullText, MediaVariants plus the earlier ones) not yet applied to MySQL; F5.2 index path and F5.4 timings not run on MySQL; 392 passed + 25 skipped
2026-11-17 | F6.1-F6.5 | done | stub features deleted (RFQ, reviews, group buy, dispute, logistics assignment; migration drops 7 tables), saved products is the one favourites route, storefront rating from order ratings, no endpoint returns an entity (architecture test); 395 passed + 25 skipped
2026-11-17 | F7.2-F7.3 | done; F7.1 open | pincode errors, one hub list, import-pincodes command and tests; seed has only 2 pincodes until the real directory is imported (needs the owner to choose and download the source); 409 passed + 25 skipped
2026-11-17 | F9.1-F9.8 | partly done | docs rewritten and generated (API_REFERENCE, DATA_MODEL), archive, SECURITY_REVIEW, DEPLOY, README; per-client rate limits, headers, health probes, request logging with correlation id, upload checks by bytes, CSV injection fix, IDOR walk; Docker, backup/restore and k6 written but never run; log sink and error tracker undecided; 457 passed + 25 skipped
2026-11-17 | F3.4 | partly done | Razorpay client hardened and tested against a fake server; one real test-mode order created with rzp_test_ keys; refund and webhook not tried live; 468 passed + 25 skipped
2026-11-17 | F4.1 | done (code) | GST tax invoice with QuestPDF, per seller and year numbering, HSN snapshot, CGST/SGST or IGST, amount in words, only after dispatch; migration AddGstInvoicing not applied; GST on delivery and platform fee are open questions; 499 passed + 25 skipped
2026-11-17 | F4.1+ | done (code) | platform fee: 18% GST on new orders once the platform company is set up in admin, deducted from the payout, tax invoice in PF series; freight stays without GST by owner decision; migration AddGstInvoicing (recreated) not applied
2026-11-17 | NIGHT 1 | done | GET /admin/audit-log (filters, paging) and PUT /admin/sellers/{id}/commission-rate (audited, range 0 to 1, null resets); 11 tests
2026-11-17 | NIGHT 2 | done | order lines keep the main product photo (thumb URL) as at checkout: OrderItems.ImageUrl, imageUrl in every order item response; migration AddOrderItemImage not applied; old orders have no photo
2026-11-17 | NIGHT 3 | done | credit notes for processed refunds (C<seller>/<FY>/<n> series, GST share like the invoice, one per refund): GET /invoices/refunds/{id}/credit-note; Invoice.RefundId; migration AddCreditNotes not applied; 532 passed + 25 skipped
2026-11-17 | NIGHT 4 | done | admin second step (TOTP authenticator app, recovery codes, lockout) via Auth:AdminMfa Off (default) or Required; admin sessions start without the Admin role until verified; refresh and cookie renewal cannot hand it back; profile has mfaPending; 12 tests; no migration needed; no client screen yet
2026-11-17 | NIGHT 5 | done | test proves Data Protection keys live in the identity database and survive a restart (P1.10); encryption at rest still needs a certificate
2026-11-17 | MIGRATIONS | applied | all 13 pending migrations applied to textileconnect_dev; AddGstInvoicing and AddCreditNotes failed on real MySQL (cannot drop an index that a foreign key needs) and were fixed by building the new index before dropping the old one; the in-memory tests could not catch this; MySQL suite still not run
2026-11-17 | MYSQL SUITE | done | full suite with MySQL: 571 passed, 1 skipped (benchmark), 0 failed; fixes were in the test setup only; benchmark at 20,000 products first run: list newest first p50 736 ms, p95 2441 ms (target 300 ms): being investigated
2026-11-18 | PERF | done | catalogue at 20,000 products: newest list 1493 ms -> 109 ms, popular 150 ms, full-text search 33-68 ms, short word 331 ms, filter counts 4681 ms -> 705 ms cold (kept 30 s when the host has a memory cache); price sorts and deep pages still 700-800 ms (see docs/PERFORMANCE.md); proven equal to the old counts on MySQL
2026-11-18 | C.0 C.1 | done | feature switches and requests for quotation (RFQ.md), 18 tests, migration AddRfq not applied to textileconnect_dev
2026-11-18 | C.2 B2B-16 | done | invoice register for the accountant: seller and admin routes, CSV, figures stored on every issued document; migration AddInvoiceRegister not applied
2026-11-18 | PERF 2 | done | Product.PriceFrom and PriceTo kept in step by MarketplaceDbContext, used by the list and the filter counts; migration AddProductPriceColumns (backfill tested on 20,000 products) not applied; full suite with MySQL 582 passed, 0 failed, 2 skipped
2026-11-18 | PERF 3 | measured | 20,000 products with stored price columns: 10 of 12 request types under 300 ms at p95 (list 85, price sort 60, search 29-46, filter counts 48-96, 8 at a time 158-237); short-word search p95 397 and page 50 p95 308 still over; benchmark still reports failure at 20,000
2026-11-29 | P16.2 | done | CSV exports: seller products (one line per variant), seller orders and retailer orders (one line per order line, from/to India dates, max 366 days, 20,000 rows), formula guard on every typed text, UTF-8 BOM; no migration; date-dependent dashboard test fixed; 590 passed + 29 skipped
2026-11-29 | P16.1 (P10.19) | done | CSV product import to spec 28: template, preview with per-row errors (error report CSV), import of ready rows only (new products are drafts, own SKU updates with updateExisting), import log from the audit trail, 2 MB / 2,000 rows, UTF-8 check, quoted values, import rate limit 10/min, bulk routes now Manufacturer only (were any approved business); gst_rate added as a required column; runs in the request, not a background job; no migration; 618 passed + 29 skipped
2026-11-29 | P15.3 | done (code) | mill profile: MillProfiles table (about, year, monthly capacity with unit, lead time, machines, self-declared certificates), GET/PUT /seller/profile with 10-item strength meter, storefront returns profile, computed metrics (min order, response rate, reply time, repeat buyers; null under 3 orders) and verification list (only GST can be Verified, from the approval record); docs/MILL_PROFILE.md; migration AddMillProfiles not applied; 625 passed + 29 skipped
2026-11-29 | STOREFRONT EMAIL | done | storefront returns the mill email only to signed-in users (null for guests, spec 27 contact gating)
2026-11-29 | P14.4 | done | home: auto-slide banner (4 s, peek, dots, Pause/Play, pauses on hover/focus/touch/sheet/hidden tab, off with reduced motion, max 5 slides: 3 text slides + admin banners), shop by use (8 tiles, word search until products get a use field), quick filters (MOQ under 50, under ₹200, smallest order first), Filters button opens the live-count sheet; RFQ slide waits for P14.3; client build, lint and smoke (108 screens) pass
