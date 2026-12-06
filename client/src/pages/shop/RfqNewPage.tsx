import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '@/api/client'
import { rfqApi } from '@/api/endpoints'
import { qk } from '@/api/keys'
import type { RfqDetail, RfqInput } from '@/api/types'
import { Button } from '@/components/ui/button'
import { Field, Input, Select, Textarea } from '@/components/ui/field'
import { PageHeader } from '@/components/ui/misc'
import { useToast } from '@/components/ui/toast'
import { useCategories } from '@/hooks'
import { fmt, S } from '@/i18n'

const UNITS = ['Piece', 'Set', 'Metre', 'Kg'] as const
const DAYS = [7, 14, 21, 30]
type Action = 'save' | 'publish' | 'delete'

export default function RfqNewPage() {
  return <RfqForm />
}

export function RfqForm({ draft }: { draft?: RfqDetail }) {
  const nav = useNavigate()
  const qc = useQueryClient()
  const toast = useToast()
  const cats = useCategories()
  const id = draft?.summary.id
  const [v, setV] = useState({
    title: draft?.summary.title ?? '',
    description: draft?.description ?? '',
    categoryId: String(draft?.summary.categoryId ?? ''),
    quantity: String(draft?.summary.quantity ?? ''),
    unit: UNITS.find((unit) => unit === draft?.summary.unit) ?? 'Piece',
    target: String(draft?.summary.targetPricePerUnit ?? ''),
    pincode: draft?.draftDeliveryPincode ?? '',
    neededBy: draft?.neededBy?.slice(0, 10) ?? '',
    days: String(draft?.draftExpiresInDays ?? 14),
  })
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [confirmDelete, setConfirmDelete] = useState(false)
  const set = (key: keyof typeof v) => (e: { target: { value: string } }) => {
    setV((values) => ({ ...values, [key]: e.target.value }))
    setConfirmDelete(false)
  }

  const change = useMutation({
    mutationFn: async (work: { action: 'delete'; id: number } | { action: 'save' | 'publish'; input: RfqInput }) => {
      if (work.action === 'delete') {
        await rfqApi.deleteDraft(work.id)
        return
      }
      if (work.action === 'save') return rfqApi.saveDraft(work.input, id)
      return id === undefined ? rfqApi.create(work.input) : rfqApi.publishDraft(id, work.input)
    },
    onSuccess: (detail, work) => {
      void qc.invalidateQueries({ queryKey: qk.rfqs })
      setConfirmDelete(false)
      if (!detail) {
        if (work.action !== 'delete') return
        nav('/shop/rfq?status=Draft', { replace: true })
        qc.removeQueries({ queryKey: qk.rfq(work.id), exact: true })
        toast.success(S.rfq.draftDeleted)
        return
      }
      qc.setQueryData(qk.rfq(detail.summary.id), detail)
      toast.success(work.action === 'save' ? S.rfq.draftSaved : S.rfq.sent)
      if (id === undefined) nav(`/shop/rfq/${detail.summary.id}`, { replace: true, viewTransition: true })
    },
    onError: (error) => {
      if (error instanceof ApiError && error.fieldErrors) {
        setErrors(Object.fromEntries(Object.entries(error.fieldErrors).map(([key, messages]) => [key, messages[0] ?? error.message])))
      }
      toast.error(error.message)
    },
  })

  const submit = (action: Exclude<Action, 'delete'>) => {
    if (change.isPending) return
    setConfirmDelete(false)
    const next: Record<string, string> = {}
    if (v.title.trim().length < 5) next.title = S.rfq.needTitle
    const quantity = Number(v.quantity)
    if (!Number.isInteger(quantity) || quantity < 1 || quantity > 1_000_000) next.quantity = S.rfq.needQty
    if (!/^[1-9]\d{5}$/.test(v.pincode.trim())) next.deliveryPincode = S.rfq.needPincode
    const target = Number(v.target)
    if (v.target.trim() && (!Number.isFinite(target) || target <= 0 || target > 10_000_000))
      next.targetPricePerUnit = S.rfq.needTarget
    setErrors(next)
    if (Object.keys(next).length) return
    change.mutate({ action, input: {
      title: v.title.trim(),
      description: v.description.trim() || undefined,
      categoryId: v.categoryId ? Number(v.categoryId) : undefined,
      quantity,
      unit: v.unit,
      targetPricePerUnit: target || undefined,
      deliveryPincode: v.pincode.trim(),
      neededBy: v.neededBy || undefined,
      expiresInDays: Number(v.days),
    } })
  }

  const publish = (e: FormEvent) => {
    e.preventDefault()
    submit('publish')
  }
  const working = (action: Action) => change.isPending && change.variables?.action === action
  const dayOptions = DAYS.includes(Number(v.days)) ? DAYS : [...DAYS, Number(v.days)].sort((a, b) => a - b)

  return (
    <div className="pb-10">
      <PageHeader title={draft ? S.rfq.editDraft : S.rfq.newTitle} back={draft ? "/shop/rfq?status=Draft" : "/shop/rfq"} />
      <form onSubmit={publish} noValidate className="mx-auto max-w-2xl space-y-4 px-4 pt-4">
        <p className="text-sm text-mute">{S.rfq.draftHint}</p>
        <Field label={S.rfq.fTitle} hint={S.rfq.fTitleHint} error={errors.title}>
          {(id, invalid) => <Input id={id} invalid={invalid} value={v.title} maxLength={120} onChange={set('title')} />}
        </Field>
        <Field label={S.rfq.fDesc} hint={S.rfq.fDescHint} error={errors.description}>
          {(id) => <Textarea id={id} value={v.description} maxLength={2000} onChange={set('description')} />}
        </Field>
        <Field label={S.rfq.fCategory} error={errors.categoryId}>
          {(id) => (
            <Select id={id} value={v.categoryId} onChange={set('categoryId')}>
              <option value="">{S.rfq.fNoCategory}</option>
              {(cats.data ?? []).map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label={S.rfq.fQty} error={errors.quantity}>
            {(id, invalid) => <Input id={id} invalid={invalid} inputMode="numeric" value={v.quantity} onChange={set('quantity')} />}
          </Field>
          <Field label={S.rfq.fUnit} error={errors.unit}>
            {(id) => (
              <Select id={id} value={v.unit} onChange={set('unit')}>
                {UNITS.map((u) => (
                  <option key={u} value={u}>
                    {S.units[u]}
                  </option>
                ))}
              </Select>
            )}
          </Field>
        </div>
        <Field label={S.rfq.fTarget} error={errors.targetPricePerUnit}>
          {(id, invalid) => <Input id={id} invalid={invalid} inputMode="decimal" value={v.target} onChange={set('target')} />}
        </Field>
        <Field label={S.rfq.fPincode} error={errors.deliveryPincode}>
          {(id, invalid) => <Input id={id} invalid={invalid} inputMode="numeric" maxLength={6} value={v.pincode} onChange={set('pincode')} />}
        </Field>
        <Field label={S.rfq.fNeededBy} error={errors.neededBy}>
          {(id, invalid) => <Input id={id} invalid={invalid} type="date" value={v.neededBy} onChange={set('neededBy')} />}
        </Field>
        <Field label={S.rfq.fDays} error={errors.expiresInDays}>
          {(id) => (
            <Select id={id} value={v.days} onChange={set('days')}>
              {dayOptions.map((d) => (
                <option key={d} value={d}>
                  {fmt(S.rfq.days, { n: d })}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <div className="grid gap-2 sm:grid-cols-2">
          <Button type="submit" size="lg" block className="fw-sourcing-primary" loading={working('publish')} disabled={change.isPending}>
            {draft ? S.rfq.publishDraft : S.rfq.submit}
          </Button>
          <Button type="button" size="lg" block variant="outline" onClick={() => submit('save')} loading={working('save')} disabled={change.isPending}>
            {draft ? S.rfq.updateDraft : S.rfq.saveDraft}
          </Button>
        </div>
        {id !== undefined && (
          <Button type="button" size="sm" variant="dangerOutline" loading={working('delete')} disabled={change.isPending}
            onClick={() => confirmDelete ? change.mutate({ action: 'delete', id }) : setConfirmDelete(true)}>
            {confirmDelete ? S.rfq.confirmDeleteDraft : S.rfq.deleteDraft}
          </Button>
        )}
      </form>
    </div>
  )
}
