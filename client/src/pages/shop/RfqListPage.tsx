import { useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { FileQuestion } from 'lucide-react'
import { rfqApi } from '@/api/endpoints'
import { qk } from '@/api/keys'
import { RfqCard, RfqPagination } from '@/components/RfqParts'
import { EmptyState, ErrorState, LinkButton, PageHeader, Segmented, Skeleton } from '@/components/ui/misc'
import { S } from '@/i18n'

const tabs = [
  { value: 'Open', label: S.rfq.tabOpen },
  { value: 'Draft', label: S.rfq.tabDraft },
  { value: 'Awarded', label: S.rfq.tabDone },
  { value: 'History', label: S.rfq.tabOld },
] as const

export default function RfqListPage() {
  const [params, setParams] = useSearchParams()
  const tab = tabs.find(({ value }) => value === params.get('status'))?.value ?? 'Open'
  const parsedPage = Number(params.get('page'))
  const page = Number.isSafeInteger(parsedPage) && parsedPage > 0 && parsedPage <= 1_000_000 ? parsedPage : 1
  const list = useQuery({ queryKey: qk.rfqList(tab, page), queryFn: () => rfqApi.list(tab, page) })
  const items = list.data?.items ?? []

  return (
    <div className="pb-6">
      <PageHeader title={S.rfq.mineTitle} back="/shop/account" action={<LinkButton to="/shop/rfq/new" className="!min-h-11 px-4 text-sm">{S.rfq.newAction}</LinkButton>} />
      <div className="px-4 pt-4">
        <Segmented
          value={tab}
          onChange={(status) => setParams({ status })}
          options={[...tabs]}
        />
        <div className="mt-4">
          {list.isLoading ? (
            <div role="status" aria-label={S.app.loading} className="space-y-3">
              <Skeleton className="h-[112px] !rounded-card" />
              <Skeleton className="h-[112px] !rounded-card" />
            </div>
          ) : list.error ? (
            <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          ) : items.length === 0 ? (
            <EmptyState
              icon={<FileQuestion className="size-7" aria-hidden />}
              title={tab === 'Draft' ? S.rfq.noDrafts : S.rfq.emptyMine}
              sub={tab === 'Open' ? S.rfq.emptyMineSub : undefined}
              action={(tab === 'Open' || tab === 'Draft') ? <LinkButton to="/shop/rfq/new">{S.rfq.newAction}</LinkButton> : undefined}
            />
          ) : (
            <ul className="space-y-3">
              {items.map((r) => (
                <li key={r.id}>
                  <RfqCard r={r} to={`/shop/rfq/${r.id}`} />
                </li>
              ))}
            </ul>
          )}
          {list.data && <RfqPagination page={page} total={list.data.total} pageSize={list.data.pageSize}
            onPage={(next) => setParams({ status: tab, page: String(next) })} />}
        </div>
      </div>
    </div>
  )
}
