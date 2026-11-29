'use client'

import { useRef, useState } from 'react'
import { field, quiet } from '@/modules/identity/components/workspace-shell'

export type QuoteItem = { label: string; amount: number }

export function readItems(data: FormData): QuoteItem[] {
  const amounts = data.getAll('itemAmount')
  return data.getAll('itemLabel').map((label, index) => ({ label: String(label), amount: Number(amounts[index]) }))
}

export function QuoteItems({ initial = [] }: { initial?: QuoteItem[] }) {
  const next = useRef(initial.length)
  const [rows, setRows] = useState(() => initial.map((item, id) => ({ ...item, id })))
  return <fieldset className="space-y-3">
    <legend className="font-semibold">Itemised charges (optional)</legend>
    {!!rows.length && <p className="text-sm">The charges must add up to the quotation total.</p>}
    {rows.map(row => <div className="grid items-end gap-2 sm:grid-cols-[1fr_8rem_auto]" key={row.id}>
      <label className="text-sm">Charge<input className={field} name="itemLabel" required maxLength={100} defaultValue={row.label} /></label>
      <label className="text-sm">Amount in LSL<input className={field} name="itemAmount" type="number" min="1" step="0.01" required defaultValue={row.amount || undefined} /></label>
      <button type="button" className={quiet} onClick={() => setRows(current => current.filter(item => item.id !== row.id))}>Remove</button>
    </div>)}
    <button type="button" className={quiet} disabled={rows.length >= 20} onClick={() => {
      const id = next.current++
      setRows(current => [...current, { id, label: '', amount: 0 }])
    }}>Add charge</button>
  </fieldset>
}
