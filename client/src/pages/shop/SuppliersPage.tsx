import { useState, type FormEvent } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Factory, MapPin } from 'lucide-react'
import { supplierApi } from '@/api/endpoints'
import { ApiError } from '@/api/client'
import type { SupplierKind } from '@/api/areas/sourcing'
import { Button } from '@/components/ui/button'
import { Field, Input, Select } from '@/components/ui/field'
import { EmptyState, ErrorState, LinkButton, PageHeader, Skeleton } from '@/components/ui/misc'
import { S } from '@/i18n'
import { useFeature } from '@/lib/useFeature'
import { useMe } from '@/auth'

const kinds: SupplierKind[] = ['TextileMill', 'Manufacturer', 'WholesaleSeller']
const pageSize = 20

export default function SuppliersPage() {
  const [params, setParams] = useSearchParams()
  const q = params.get('q') ?? ''
  const kind = kinds.find((value) => value === params.get('kind'))
  const rawMoq = Number(params.get('maxMoq'))
  const maxMoq = Number.isSafeInteger(rawMoq) && rawMoq > 0 && rawMoq <= 1_000_000 ? rawMoq : undefined
  const rawPage = Number(params.get('page'))
  const page = Number.isSafeInteger(rawPage) && rawPage >= 1 && rawPage <= 1_000_000 ? rawPage : 1
  const query = useQuery({
    queryKey: ['suppliers', q, kind, maxMoq, page],
    queryFn: () => supplierApi.list({ q: q || undefined, businessKind: kind, maxMoq, page }),
  })
  const total = query.data?.total ?? 0
  const pageCount = Math.max(1, Math.ceil(total / (query.data?.pageSize || pageSize)))
  const changePage = (next: number) => setParams(new URLSearchParams([...params].filter(([key]) => key !== 'page').concat([['page', String(next)]])))

  return (
    <div className="fw-sourcing pb-8">
      <PageHeader title={S.sourcing.title} back="/shop" />
      <div className="mx-auto max-w-3xl px-4 pt-4 sm:px-6">
        <SupplierFilters key={JSON.stringify([q, kind, maxMoq])} q={q} kind={kind} maxMoq={maxMoq} onSearch={setParams} />
        <div className="mt-5">
          {query.isLoading ? <div role="status" aria-label={S.app.loading}><Skeleton className="h-32" /></div> :
            query.error ? <ErrorState error={query.error} onRetry={() => void query.refetch()} /> :
            !query.data?.items.length ? <EmptyState title={S.sourcing.noResults}
              action={<Button variant="outline" onClick={() => setParams(new URLSearchParams())}>{S.sourcing.clear}</Button>} /> :
            <ul className="grid gap-3 sm:grid-cols-2">
              {query.data.items.map((supplier) => (
                <li key={supplier.id}>
                  <Link to={`/shop/suppliers/${supplier.id}`} viewTransition className="fw-sourcing-panel press flex min-h-24 gap-3 p-4">
                    <span className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-brand-soft text-brand"><Factory size={19} aria-hidden /></span>
                    <span className="min-w-0">
                      <strong className="block break-words text-base">{supplier.displayName}</strong>
                      <span className="mt-1 block text-sm text-mute">{supplier.businessKind ? S.sourcing.kinds[supplier.businessKind] : S.sourcing.genericSupplier}</span>
                      {supplier.city && <span className="mt-1 flex items-center gap-1 text-sm text-mute"><MapPin size={14} aria-hidden />{supplier.city}</span>}
                    </span>
                  </Link>
                </li>
              ))}
            </ul>}
          {!query.error && query.data && (pageCount > 1 || page > 1) && <nav className="mt-5 flex items-center justify-between gap-3" aria-label={S.sourcing.pages}>
            <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => changePage(page - 1)}>{S.sourcing.previous}</Button>
            <span className="text-sm tabular-nums text-mute">{page} / {pageCount}</span>
            <Button variant="outline" size="sm" disabled={page >= pageCount} onClick={() => changePage(page + 1)}>{S.sourcing.next}</Button>
          </nav>}
        </div>
      </div>
    </div>
  )
}

function SupplierFilters({ q, kind, maxMoq, onSearch }: {
  q: string; kind?: SupplierKind; maxMoq?: number; onSearch: (params: URLSearchParams) => void
}) {
  const [term, setTerm] = useState(q)
  const [selected, setSelected] = useState(kind ?? '')
  const [quantity, setQuantity] = useState(maxMoq ? String(maxMoq) : '')
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const filters = new URLSearchParams()
    if (term.trim()) filters.set('q', term.trim())
    if (selected) filters.set('kind', selected)
    if (quantity) filters.set('maxMoq', quantity)
    onSearch(filters)
  }
  return (
    <form onSubmit={submit} className="fw-sourcing-panel grid gap-4 p-4 sm:grid-cols-2 sm:p-5">
      <div className="sm:col-span-2">
        <Field label={S.sourcing.search}>
          {(id) => <Input id={id} type="search" value={term} maxLength={100} onChange={(e) => setTerm(e.target.value)} />}
        </Field>
      </div>
      <Field label={S.sourcing.type}>
        {(id) => <Select id={id} value={selected} onChange={(e) => setSelected(kinds.find((value) => value === e.target.value) ?? '')}>
          <option value="">{S.sourcing.allKinds}</option>
          {kinds.map((value) => <option key={value} value={value}>{S.sourcing.kinds[value]}</option>)}
        </Select>}
      </Field>
      <Field label={S.sourcing.maxMoq}>
        {(id) => <Input id={id} value={quantity} type="number" min={1} max={1000000} onChange={(e) => setQuantity(e.target.value)} />}
      </Field>
      <Button type="submit" className="fw-sourcing-primary sm:col-span-2">{S.sourcing.search}</Button>
    </form>
  )
}

export function SupplierDetailPage() {
  const id = Number(useParams().id)
  const validId = Number.isSafeInteger(id) && id > 0
  const rfqEnabled = useFeature('Rfq')
  const { data: me } = useMe()
  const q = useQuery({ queryKey: ['suppliers', 'detail', id], queryFn: () => supplierApi.get(id), enabled: validId })
  const supplier = q.data
  const missing = !validId || (q.error instanceof ApiError && q.error.status === 404)
  return (
    <div className="fw-sourcing pb-8">
      <PageHeader title={S.sourcing.profile} back="/shop/suppliers" />
      <div className="mx-auto max-w-2xl px-4 pt-4 sm:px-6">
        {missing ? <EmptyState title={S.sourcing.unavailable} action={<LinkButton to="/shop/suppliers">{S.sourcing.title}</LinkButton>} /> :
          q.error ? <ErrorState error={q.error} onRetry={() => void q.refetch()} /> :
          !supplier ? <div role="status" aria-label={S.app.loading}><Skeleton className="h-32" /></div> :
          <section className="fw-sourcing-panel p-5 sm:p-7">
            <Factory className="mb-3 text-brand" size={24} aria-hidden />
            <h1 className="break-words text-2xl font-semibold tracking-tight">{supplier.displayName}</h1>
            <p className="mt-2 text-sm text-mute">{supplier.businessKind ? S.sourcing.kinds[supplier.businessKind] : S.sourcing.genericSupplier}</p>
            {supplier.city && <p className="mt-1 flex items-center gap-1 text-sm text-mute"><MapPin size={14} aria-hidden />{supplier.city}</p>}
            {rfqEnabled && me?.business?.verificationStatus === 'Approved' && <div className="mt-5 border-t border-line pt-4">
              <p className="mb-3 text-sm text-mute">{S.sourcing.marketRequest}</p>
              <LinkButton className="fw-sourcing-primary" to="/shop/rfq/new">{S.rfq.newAction}</LinkButton>
            </div>}
          </section>}
      </div>
    </div>
  )
}
