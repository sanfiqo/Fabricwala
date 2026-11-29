import { Link } from 'react-router-dom'
import { S } from '@/i18n'

/**
 * Shop by use (FM-204). Products have no "use" field yet (Phase 17), so each tile runs the normal word search, which matches titles, materials and descriptions.
 * The search words stay English because product text is English.
 */
const USES = [
  ['saree', 'saree'],
  ['kurti', 'kurti'],
  ['shirting', 'shirting'],
  ['suiting', 'suiting'],
  ['shawl', 'shawl'],
  ['winter', 'winter'],
  ['lehenga', 'lehenga'],
  ['upholstery', 'upholstery'],
] as const

export function ShopByUse() {
  return (
    <section aria-labelledby="shop-by-use" className="px-5 pt-6">
      <h2 id="shop-by-use" className="text-lg font-semibold tracking-[-0.01em]">{S.home.useTitle}</h2>
      <ul className="mt-3 grid grid-cols-4 gap-2">
        {USES.map(([key, q]) => (
          <li key={key}>
            <Link
              to={`/shop/products?q=${encodeURIComponent(q)}`}
              viewTransition
              className="press flex min-h-[72px] items-center justify-center rounded-2xl border border-line bg-surface px-1.5 text-center text-[13px] font-medium leading-tight"
            >
              {S.home.uses[key]}
            </Link>
          </li>
        ))}
      </ul>
    </section>
  )
}
