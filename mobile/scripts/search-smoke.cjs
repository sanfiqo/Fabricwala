// Run from the repo root after Expo web export. No production requests.
const { chromium } = require("../../client/node_modules/playwright-core");
const assert = require("node:assert/strict");
const path = require("node:path");
(async () => {
  const b = await chromium.launch({
    executablePath: process.env.CHROME_PATH || "/usr/bin/chromium",
    args: ["--no-sandbox"],
  });
  const p = await b.newPage({ viewport: { width: 390, height: 844 } });
  p.setDefaultTimeout(5000);
  let role = "Retailer",
    saved = [],
    last = {},
    errors = [];
  let wishlist = [],
    sample = {
      id: 5,
      productTitle: "Indigo twill",
      version: 1,
      status: "Requested",
    };
  const rfq = {
    id: 8,
    title: "Indigo denim",
    quantity: 100,
    unit: "Metre",
    deliveryCity: "Surat",
    status: "Open",
    expiresAt: "2030-12-01",
  };
  const product = {
    sellerBusinessId: 3,
    availableStock: 120,
    variants: [{ id: 1, isActive: true, stockQty: 120, colour: "Blue" }],
    id: 1,
    slug: "indigo",
    title: "Indigo twill",
    moq: 20,
    priceFrom: 90,
    unit: "Metre",
    sellerName: "Demo mill",
    dispatchDays: 7,
  };
  const txt = (t) => p.getByText(t, { exact: true }).first(),
    click = (t) => txt(t).click(),
    fill = (l, v) => p.getByLabel(l, { exact: true }).fill(v);
  p.on("pageerror", (e) => errors.push(e.message));
  try {
    await p.route("**/*", async (r) => {
      const req = r.request(),
        url = new URL(req.url()),
        key = url.pathname.slice(8),
        q = Object.fromEntries(url.searchParams);
      if (!url.pathname.startsWith("/api/v1/"))
        return r.fulfill({
          path: path.join(
            "mobile/dist",
            url.pathname === "/"
              ? "index.html"
              : decodeURIComponent(url.pathname),
          ),
        });
      last[key] = q;
      const page = (items, total = items.length) => ({
        items,
        total,
        page: +q.page || 1,
        pageSize: +q.pageSize || 12,
      });
      if (key === "saved-searches" && req.method() === "POST")
        saved = [{ id: 10, ...req.postDataJSON() }];
      if (key === "saved-searches/10" && req.method() === "DELETE") saved = [];
      if (key === "saved-products/1")
        wishlist =
          req.method() === "DELETE"
            ? []
            : [{ ...product, available: true, productId: 1 }];
      if (key === "sample-requests" && req.method() === "POST") {
        assert.ok(req.postDataJSON().requestKey);
        return r.fulfill({ json: { request: sample, history: [] } });
      }
      if (
        key === "sample-requests/5/respond" ||
        key === "sample-requests/5/decisions"
      ) {
        const body = req.postDataJSON();
        assert.equal(body.expectedVersion, sample.version);
        sample = {
          ...sample,
          version: sample.version + 1,
          status: body.status,
        };
        return r.fulfill({ json: { request: sample, history: [] } });
      }
      const data = {
        "saved-products": page(wishlist),
        "suppliers/3": { id: 3, displayName: "Demo mill" },
        "sample-requests": page([sample]),
        "sample-requests/5": { request: sample, history: [] },
        rfqs: page([rfq]),
        "rfqs/8": { summary: rfq },
        "seller/products": page([product]),
        "seller/inventory/alerts": {
          alerts: [{ id: 20, sku: "TWILL-001", stockQty: 0 }],
        },
        "seller/products/1": product,
        "products/linen": {
          ...product,
          id: 2,
          slug: "linen",
          title: "Fine linen",
        },
        "auth/me": {
          userId: role,
          roles: [role],
          business: { type: role, verificationStatus: "Approved" },
        },
        "auth/csrf": { token: "fixture" },
        features: { Rfq: true },
        "notifications/unread-count": { count: 0 },
        "products/filters": {
          total: 13,
          categories: [],
          materials: [{ value: "Cotton", count: 13 }],
          colours: [{ value: "Blue", count: 5 }],
          states: [],
          cities: [],
          sizes: [],
          seasons: [],
        },
        products: ["missing", "cottn"].includes(q.q)
          ? page([])
          : page(
              [
                product,
                { ...product, id: 2, slug: "linen", title: "Fine linen" },
              ],
              13,
            ),
        "products/indigo": product,
        "saved-searches": page(saved),
        "saved-searches/10": {},
        "businesses/onboarding/business-kinds": [
          {
            businessType: "Manufacturer",
            name: "Textile mill",
            businessKind: "TextileMill",
          },
          {
            businessType: "Retailer",
            name: "Designer",
            businessKind: "Designer",
          },
        ],
        cities: [{ id: 42, name: "Surat" }],
        suppliers: page([{ id: 3, displayName: "Demo supplier" }]),
        buyers: page([{ id: 2, displayName: "Demo buyer" }]),
        "seller/rfqs": page([rfq]),
      };
      return r.fulfill({ json: data[key] ?? {} });
    });
    await p.goto("http://localhost:8880/");
    await click("Fabrics");
    await fill("Search fabrics or materials", "cotton & silk");
    await click("Filters");
    await fill("Min ₹", "200");
    await fill("Max ₹", "100");
    await txt("Minimum price exceeds maximum price.").waitFor();
    await fill("Min ₹", "70");
    await fill("Maximum MOQ", "50");
    await click("Cotton (13)");
    await click("Apply filters");
    await click("Sort");
    await click("Price ↑");
    await click("Next");
    await txt("13 results · Page 2").waitFor();
    assert.deepEqual(last.products, {
      q: "cotton & silk",
      page: "2",
      pageSize: "12",
      minPrice: "70",
      maxPrice: "100",
      maxMoq: "50",
      material: "Cotton",
      sort: "price-asc",
    });
    await click("Indigo twill");
    await txt("Create public request").waitFor();
    await p.getByLabel("Back", { exact: true }).click();
    await txt("13 results · Page 2").waitFor();
    await click("Save search");
    await fill("Search name", "Summer");
    await click("Save to account");
    await txt("Search saved to your account.").waitFor();
    assert.equal(saved[0].filters.maxMoq, 50);
    await click("Clear all");
    await click("Saved");
    await click("Summer");
    await txt("13 results · Page 1").waitFor();
    assert.equal(last.products.material, "Cotton");
    await click("Saved");
    await click("Remove");
    await click("Delete");
    await txt("No saved searches yet.").waitFor();
    await click("Close");
    await fill("Search fabrics or materials", "missing");
    await click("Reset search");
    await click("Suppliers");
    await click("Filters");
    await click("Surat");
    await click("Textile mill");
    await click("Apply filters");
    await txt("Demo supplier").waitFor();
    assert.equal(last.suppliers.cityId, "42");
    assert.equal(last.suppliers.businessKind, "TextileMill");
    assert.ok(!last.buyers);
    role = "Manufacturer";
    await p.reload();
    await p.getByLabel("Choose search category").click();
    await click("Advanced filters");
    await click("Designer");
    await click("Apply filters");
    await txt("Demo buyer").waitFor();
    assert.equal(last.buyers.businessKind, "Designer");
    role = "Retailer";
    await p.reload();
    const hub = async () => {
      await click("Home");
      await click("Tools");
    };
    await p.locator("input").first().fill("cot");
    await txt("cotton").waitFor();
    await p.locator("input").first().fill("cottn");
    await click("Did you mean cotton?");
    await click("Indigo twill");
    await txt("120 Metre available").waitFor();
    await click("Save to wishlist");
    await click("Open wishlist");
    await click("Indigo twill");
    await click("Add to comparison");
    await click("Fabrics");
    await click("Fine linen");
    await click("Add to comparison");
    await click("Compare (2)");
    await txt("Stock").waitFor();
    assert.equal(
      await p.getByText("Starting price", { exact: true }).count(),
      2,
    );
    await click("Suppliers");
    await click("Demo supplier");
    await click("Save supplier on device");
    await p.reload();
    await click("Tools");
    await txt("Demo mill").waitFor();
    await txt("Fabrics · cotton").waitFor();
    await click("Match suppliers");
    await click("Indigo denim");
    await click("View fabric");
    await click("Request sample");
    await click("Send request");
    await txt("Sample #5 · Requested").waitFor();
    role = "Manufacturer";
    await p.reload();
    await click("Tools");
    assert.equal(await txt("Wishlist").count(), 0);
    await click("Check low stock");
    await txt("TWILL-001").waitFor();
    await click("Out of stock");
    await p.waitForFunction(() =>
      document.body.textContent.includes("TWILL-001"),
    );
    assert.equal(last["seller/inventory/alerts"].threshold, "0");
    await click("Match buyer requests");
    await click("Indigo twill");
    await txt("View buyer request").waitFor();
    await hub();
    await click("Sample requests");
    await click("Indigo twill");
    await click("Accept");
    await click("Confirm · Accept");
    await click("Mark dispatched");
    await click("Confirm · Mark dispatched");
    await txt("Sample #5 · Dispatched").waitFor();
    role = "Retailer";
    await p.reload();
    await click("Tools");
    await click("Sample requests");
    await click("Indigo twill");
    await click("Approve sample");
    await click("Confirm · Approve sample");
    await txt("Sample #5 · Approved").waitFor();
    await hub();
    await click("Wishlist");
    await click("Remove");
    await txt("No saved fabrics on this page.").waitFor();
    console.log(
      "PASS: comparison, wishlist, supplier storage, samples, stock, matches, history and typo correction",
    );
    assert.deepEqual(errors, []);
    console.log(
      "PASS: filters, encoding, validation, paging, back, saved searches, empty state and role directories",
    );
  } catch (e) {
    console.error((await p.locator("body").innerText()).slice(0, 400));
    throw e;
  } finally {
    await b.close();
  }
})();
