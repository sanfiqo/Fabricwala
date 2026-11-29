import { Link } from 'react-router-dom'
import { S } from '@/i18n'

const chip = 'press inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-chip border border-line bg-surface px-4 text-sm'

/** Quick-filter row (FM-201/203): each chip applies one filter. The round Filters button beside the search opens the full sheet with its live count. */
export function QuickFilters() {
  return (
    <nav aria-label={S.home.quickFilters} className="mt-3 flex gap-2 overflow-x-auto px-5 pb-1 [scrollbar-width:none]">
      <Link to="/shop/products?maxMoq=49" viewTransition className={chip}>{S.home.moqUnder50}</Link>
      <Link to="/shop/products?maxPrice=200" viewTransition className={chip}>{S.home.under200}</Link>
      <Link to="/shop/products?sort=moq-asc" viewTransition className={chip}>{S.shop.sortMoq}</Link>
    </nav>
  )
}
