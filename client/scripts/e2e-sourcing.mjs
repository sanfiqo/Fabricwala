import assert from 'node:assert/strict'
import { chromium } from 'playwright-core'
import { login } from './lib.mjs'

const url = process.env.E2E_URL?.replace(/\/$/, '')
if (!url || !['127.0.0.1', 'localhost'].includes(new URL(url).hostname)) {
  throw new Error('Set E2E_URL to the isolated local test app. This script creates and approves test businesses.')
}

const browser = await chromium.launch({
  executablePath: process.env.PW_EXECUTABLE,
  headless: true,
})
const browserErrors = []
const desktop = { width: 1440, height: 900 }
const mobile = { width: 390, height: 844 }

async function openSession(viewport) {
  const context = await browser.newContext({ viewport, serviceWorkers: 'block' })
  await context.addInitScript(() => localStorage.setItem('tc_lang', 'en'))
  const page = await context.newPage()
  page.setDefaultTimeout(12_000)
  page.on('pageerror', error => browserErrors.push(error.message))
  return page
}

try {
  const admin = await openSession(desktop)
  await login(admin, url, '9999900000', '**/admin')
  const csrf = await admin.request.get(url + '/api/v1/auth/csrf')
  assert.ok(csrf.ok(), 'Admin session could not get a CSRF token')
  const { token } = await csrf.json()
  const flag = await admin.request.put(url + '/api/v1/admin/features/Rfq', {
    headers: { 'X-CSRF-TOKEN': token },
    data: { on: true },
  })
  assert.ok(flag.ok(), 'Admin could not enable RFQ')
  assert.equal((await flag.json()).Rfq, true)

  const pending = await openSession(mobile)
  await login(pending, url, '9999900014', '**/pending')
  await pending.goto(url + '/seller/rfq')
  await pending.waitForURL('**/pending')
  await pending.context().close()

  const [desktopBuyer, mobileBuyer, desktopSeller, mobileSeller] = await Promise.all([
    openSession(desktop), openSession(mobile), openSession(desktop), openSession(mobile),
  ])
  for (const [index, buyer, seller] of [[0, desktopBuyer, desktopSeller], [1, mobileBuyer, mobileSeller]]) {
    const phone = '99991' + String(Date.now() + index).slice(-5)
    const business = 'Pilot Buyer ' + phone.slice(-5)
    const requirement = 'Pilot cotton fabric ' + phone.slice(-5)
    // Each viewport uses a different seeded supplier so normal SMS cooldowns stay enabled.
    const supplier = index === 0
      ? { phone: '9999900002', query: 'Kapoor', name: 'Kapoor Knits' }
      : { phone: '9999900011', query: 'Shree Kurti', name: 'Shree Kurti House' }

    await login(buyer, url, phone, '**/register')
    await buyer.locator('input[autocomplete=organization]').fill(business)
    await buyer.locator('input[autocomplete=postal-code]').fill('452001')
    await buyer.getByText('Indore, Madhya Pradesh').waitFor()
    await buyer.locator('input[autocomplete=address-line1]').fill('12 Market Road')
    await buyer.locator('form button[type=submit]').click()
    await buyer.getByRole('button', { name: /Send for approval/ }).click()
    await buyer.waitForURL('**/pending')
    await buyer.goto(url + '/shop/rfq/new')
    await buyer.waitForURL('**/pending')

    await admin.goto(url + '/admin/businesses')
    await admin.getByRole('link', { name: new RegExp(business) }).click()
    await admin.getByRole('button', { name: 'Approve', exact: true }).click()
    await admin.waitForURL('**/admin/businesses')
    await buyer.getByRole('button', { name: /Check again/ }).click()
    await buyer.waitForURL('**/shop')

    const catalogSearch = buyer.getByRole('searchbox').first()
    await catalogSearch.fill('puffer')
    await catalogSearch.press('Enter')
    await buyer.locator('a[href^="/shop/p/"]').first().waitFor()
    await buyer.goto(url + '/shop')
    await buyer.getByRole('link', { name: 'Find suppliers' }).click()
    await buyer.getByRole('searchbox').fill(supplier.query)
    await buyer.getByRole('button', { name: 'Search suppliers' }).click()
    await buyer.getByRole('link', { name: new RegExp(supplier.name) }).click()
    await buyer.getByRole('heading', { name: supplier.name }).waitFor()
    await buyer.getByRole('link', { name: 'New request' }).click()
    await buyer.getByLabel('What do you need?').fill(requirement)
    await buyer.getByLabel('Quantity', { exact: true }).fill('100')
    await buyer.getByLabel('Delivery pincode').fill('452001')
    await buyer.getByRole('button', { name: 'Save draft' }).click()
    await buyer.getByRole('heading', { name: 'Edit draft' }).waitFor()
    const draftId = new URL(buyer.url()).pathname.split('/').at(-1)
    await buyer.reload()
    await buyer.getByRole('heading', { name: 'Edit draft' }).waitFor()
    assert.equal(await buyer.getByLabel('Delivery pincode').inputValue(), '452001')
    await buyer.getByLabel('Quantity', { exact: true }).fill('120')
    await buyer.getByRole('button', { name: 'Save changes' }).click()
    await buyer.getByText('Draft saved', { exact: true }).waitFor()
    await buyer.goto(url + '/shop/rfq')
    await buyer.getByRole('tab', { name: 'Drafts', exact: true }).click()
    await buyer.getByRole('link', { name: new RegExp(requirement) }).click()
    assert.equal(await buyer.getByLabel('Quantity', { exact: true }).inputValue(), '120')

    await login(seller, url, supplier.phone, '**/seller')
    assert.equal((await seller.request.get(url + '/api/v1/seller/rfqs/' + draftId)).status(), 404)
    await buyer.getByRole('button', { name: 'Publish request' }).click()
    await buyer.getByRole('heading', { name: requirement }).waitFor()
    await seller.getByRole('link', { name: 'Quote requests' }).click()
    await seller.getByRole('link', { name: new RegExp(requirement) }).click()
    await seller.getByLabel('Your price per unit').fill('100')
    await seller.getByLabel('Days to deliver').fill('14')
    await seller.getByRole('button', { name: 'Send quotation' }).click()
    await seller.getByRole('button', { name: 'Update quotation' }).waitFor()
    assert.equal(await seller.getByText('Buyer contact', { exact: true }).count(), 0)

    await buyer.goto(url + '/shop/notifications')
    await buyer.getByRole('button', { name: new RegExp('New quotation.*' + requirement) }).click()
    await buyer.getByRole('button', { name: 'Accept this quotation' }).waitFor()
    assert.equal(await buyer.getByText('Contact the maker', { exact: true }).count(), 0)
    await buyer.getByRole('button', { name: 'Accept this quotation' }).click()
    await buyer.getByRole('button', { name: 'Tap again to confirm' }).click()
    await buyer.getByText('Awarded', { exact: true }).waitFor()
    await buyer.getByText('Contact the maker', { exact: true }).waitFor()
    await seller.reload()
    await seller.getByText('Buyer contact', { exact: true }).waitFor()
    if (index === 0) {
      await buyer.goto(url + '/shop/rfq/new')
      await buyer.getByLabel('What do you need?').fill('Disposable test draft')
      await buyer.getByLabel('Quantity', { exact: true }).fill('10')
      await buyer.getByLabel('Delivery pincode').fill('452001')
      await buyer.getByRole('button', { name: 'Save draft' }).click()
      await buyer.getByRole('button', { name: 'Delete draft', exact: true }).click()
      await buyer.getByRole('button', { name: 'Confirm delete draft' }).click()
      await buyer.getByText('No drafts yet', { exact: true }).waitFor()
    }
    console.log(`Passed ${index === 0 ? 'desktop (1440px)' : 'mobile (390px)'} sourcing flow`)
  }

  assert.deepEqual(browserErrors, [])
} finally {
  await browser.close()
}
