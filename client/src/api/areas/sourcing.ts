import { get } from '../client'
import type { Page } from '../types'

export type SupplierKind = 'TextileMill' | 'Manufacturer' | 'WholesaleSeller'
export interface SupplierProfile {
  id: number
  displayName: string
  businessKind: SupplierKind | null
  city: string | null
}

export const supplierApi = {
  list: (query: { q?: string; businessKind?: SupplierKind; maxMoq?: number; page: number }) =>
    get<Page<SupplierProfile>>('suppliers', { ...query, pageSize: 20 }),
  get: (id: number) => get<SupplierProfile>(`suppliers/${id}`),
}
