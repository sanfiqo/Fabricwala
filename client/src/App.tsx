import { lazy, Suspense, useEffect } from 'react'
import { preloadShopRoutes } from '@/preload'
import { Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { useMe, homeFor, useUnauthorizedListener, Gate } from '@/auth'
import { AppShell } from '@/components/AppShell'
import { PageLoading, LinkButton, EmptyState, ErrorState } from '@/components/ui/misc'
import { S } from '@/i18n'
import { useFeatures } from '@/lib/useFeature'
const LoginPage = lazy(() => import('@/pages/LoginPage'))
const RegisterPage = lazy(() => import('@/pages/RegisterPage'))
const PendingPage = lazy(() => import('@/pages/PendingPage'))
const ShopHome = lazy(() => import('@/pages/shop/ShopHome'))
const ProductListPage = lazy(() => import('@/pages/shop/ProductListPage'))
const ProductPage = lazy(() => import('@/pages/shop/ProductPage'))
const CartPage = lazy(() => import('@/pages/shop/CartPage'))
const CheckoutPage = lazy(() => import('@/pages/shop/CheckoutPage'))
const SessionExpiredPage = lazy(() => import('@/pages/SessionExpiredPage'))
const NotificationsPage = lazy(() => import('@/pages/NotificationsPage'))
const ReportPage = lazy(() => import('@/pages/shop/ReportPage'))
const SellerHome = lazy(() => import('@/pages/seller/SellerHome'))
const PayoutsPage = lazy(() => import('@/pages/seller/PayoutsPage'))
const AdminHome = lazy(() => import('@/pages/admin/AdminHome'))
const AdminReviewPage = lazy(() => import('@/pages/admin/AdminReviewPage'))
const AccountPage = lazy(() => import('@/pages/shop/AccountPage'))
const OrdersPage = lazy(() => import('@/pages/shop/OrdersPage').then((m) => ({ default: m.OrdersPage })))
const OrderDetailPage = lazy(() => import('@/pages/shop/OrdersPage').then((m) => ({ default: m.OrderDetailPage })))
const SellerProductsPage = lazy(() => import('@/pages/seller/SellerProductsPage'))
const ProductEditorPage = lazy(() => import('@/pages/seller/ProductEditorPage'))
const AdminBusinessesPage = lazy(() => import('@/pages/admin/AdminBusinessesPage'))
const AdminSettingsPage = lazy(() => import('@/pages/admin/AdminSettingsPage'))
const AdminShippingPage = lazy(() => import('@/pages/admin/AdminShippingPage'))
const SellerOrdersPage = lazy(() => import('@/pages/seller/SellerOrdersPage').then((m) => ({ default: m.SellerOrdersPage })))
const SellerOrderDetailPage = lazy(() => import('@/pages/seller/SellerOrdersPage').then((m) => ({ default: m.SellerOrderDetailPage })))

const SuppliersPage = lazy(() => import('@/pages/shop/SuppliersPage'))
const SupplierDetailPage = lazy(() => import('@/pages/shop/SuppliersPage').then((m) => ({ default: m.SupplierDetailPage })))
const RfqListPage = lazy(() => import('@/pages/shop/RfqListPage'))
const RfqNewPage = lazy(() => import('@/pages/shop/RfqNewPage'))
const RfqDetailPage = lazy(() => import('@/pages/shop/RfqDetailPage'))
const SellerRfqPage = lazy(() => import('@/pages/seller/SellerRfqPage'))
const SellerRfqDetailPage = lazy(() => import('@/pages/seller/SellerRfqDetailPage'))

function EnabledRfq({ home }: { home: string }) {
  const flags = useFeatures()
  if (flags.isLoading) return <PageLoading />
  if (flags.error) return <ErrorState error={flags.error} onRetry={() => void flags.refetch()} />
  if (flags.data?.Rfq !== true)
    return <EmptyState title={S.sourcing.rfqOff} action={<LinkButton to={home}>{S.app.goHome}</LinkButton>} />
  return <div className="fw-sourcing"><Outlet /></div>
}

function RootRedirect() {
  const { data: me, isLoading } = useMe()
  if (isLoading) return <PageLoading />
  return <Navigate to={homeFor(me)} replace />
}

export default function App() {
  useUnauthorizedListener()
  useEffect(preloadShopRoutes, [])
  return (
    <Suspense fallback={<PageLoading />}>
    <Routes>
      <Route path="/" element={<RootRedirect />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/session-expired" element={<SessionExpiredPage />} />

      <Route element={<Gate />}>
        <Route element={<AppShell />}>
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/pending" element={<PendingPage />} />
        </Route>
      </Route>

      <Route element={<Gate area="Retailer" allowPending />}>
        <Route element={<AppShell />}>
          <Route path="/shop" element={<ShopHome />} />
          <Route path="/shop/products" element={<ProductListPage />} />
          <Route path="/shop/suppliers" element={<SuppliersPage />} />
          <Route path="/shop/suppliers/:id" element={<SupplierDetailPage />} />
          <Route path="/shop/p/:slug" element={<ProductPage />} />
          <Route path="/shop/account" element={<AccountPage />} />
          <Route path="/shop/notifications" element={<NotificationsPage />} />
        </Route>
      </Route>

      <Route element={<Gate area="Retailer" />}>
        <Route element={<AppShell />}>
          <Route element={<EnabledRfq home="/shop" />}>
            <Route path="/shop/rfq" element={<RfqListPage />} />
            <Route path="/shop/rfq/new" element={<RfqNewPage />} />
            <Route path="/shop/rfq/:id" element={<RfqDetailPage />} />
          </Route>
          <Route path="/shop/cart" element={<CartPage />} />
          <Route path="/shop/checkout" element={<CheckoutPage />} />
          <Route path="/shop/orders" element={<OrdersPage />} />
          <Route path="/shop/orders/:id" element={<OrderDetailPage />} />
          <Route path="/shop/orders/:id/report" element={<ReportPage />} />
        </Route>
      </Route>

      <Route element={<Gate area="Manufacturer" />}>
        <Route element={<AppShell />}>
          <Route path="/seller" element={<SellerHome />} />
          <Route element={<EnabledRfq home="/seller" />}>
            <Route path="/seller/rfq" element={<SellerRfqPage />} />
            <Route path="/seller/rfq/:id" element={<SellerRfqDetailPage />} />
          </Route>
          <Route path="/seller/account" element={<AccountPage />} />
          <Route path="/seller/notifications" element={<NotificationsPage />} />
          <Route path="/seller/payouts" element={<PayoutsPage />} />
          <Route path="/seller/products" element={<SellerProductsPage />} />
          <Route path="/seller/products/new" element={<ProductEditorPage />} />
          <Route path="/seller/products/:id" element={<ProductEditorPage />} />
          <Route path="/seller/orders" element={<SellerOrdersPage />} />
          <Route path="/seller/orders/:id" element={<SellerOrderDetailPage />} />
        </Route>
      </Route>

      <Route element={<Gate area="Admin" />}>
        <Route element={<AppShell />}>
          <Route path="/admin" element={<AdminHome />} />
          <Route path="/admin/businesses" element={<AdminBusinessesPage />} />
          <Route path="/admin/businesses/:id" element={<AdminReviewPage />} />
          <Route path="/admin/settings" element={<AdminSettingsPage />} />
          <Route path="/admin/shipping" element={<AdminShippingPage />} />
        </Route>
      </Route>

      <Route path="*" element={<EmptyState title={S.app.notFound} action={<LinkButton to="/">{S.app.goHome}</LinkButton>} />} />
    </Routes>
    </Suspense>
  )
}
