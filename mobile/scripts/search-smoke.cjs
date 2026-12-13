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
  const product = {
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
      const data = {
        "auth/me": {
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
        products: q.q === "missing" ? page([]) : page([product], 13),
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
        "seller/rfqs": page([]),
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
