'use client'

import { useRef, type FormEvent } from 'react'
import { categories, districts } from '../data/demo-providers'
import { MarketIcon } from './market-icons'
import { marketButton } from './market-shell'

export type Filters = { q: string; category: string; district: string; price: string; rating: string; sort: string }

export function CatalogFilters({ filters }: { filters: Filters }) {
  const drawer = useRef<HTMLDialogElement>(null)
  const style = 'mt-1 min-h-11 w-full rounded-lg border border-[#d6e2da] bg-white px-3 text-sm text-[#17372e] focus-visible:outline-2'
  function fields() {
    return <>
      <label className="block text-xs font-semibold">Search<input name="q" defaultValue={filters.q} maxLength={100} className={style} placeholder="e.g. Plumbers" /></label>
      <label className="block text-xs font-semibold">Category<select name="category" defaultValue={filters.category} className={style}>
        <option value="">All categories</option>{categories.map(([key, label]) => <option key={key} value={key}>{label}</option>)}
      </select></label>
      <label className="block text-xs font-semibold">District<select name="district" defaultValue={filters.district} className={style}>
        <option value="">All of Lesotho</option>{districts.map(district => <option key={district}>{district}</option>)}
      </select></label>
      <label className="block text-xs font-semibold">Maximum price<select name="price" defaultValue={filters.price} className={style}>
        <option value="">Any price</option><option value="200">M200</option><option value="300">M300</option><option value="500">M500</option>
      </select></label>
      <label className="block text-xs font-semibold">Minimum rating<select name="rating" defaultValue={filters.rating} className={style}>
        <option value="">Any rating</option><option value="4.7">4.7 and up</option><option value="4.8">4.8 and up</option><option value="4.9">4.9 and up</option>
      </select></label>
      <label className="block text-xs font-semibold">Sort by<select name="sort" defaultValue={filters.sort} className={style}>
        <option value="">Featured</option><option value="price-asc">Lowest price</option><option value="price-desc">Highest price</option><option value="rating">Highest rated</option><option value="name">Name A–Z</option>
      </select></label>
    </>
  }
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const params = new URLSearchParams()
    for (const [name, value] of new FormData(event.currentTarget)) if (typeof value === 'string' && value.trim()) params.set(name, value.trim())
    window.location.assign(params.size ? `/explore?${params}` : '/explore')
  }
  return <>
    <form action="/explore" onSubmit={submit} className="hidden items-end gap-3 rounded-2xl border border-[#dce7e0] bg-[#f4f8f5] p-4 md:grid md:grid-cols-3 xl:grid-cols-7">
      {fields()}<button className={marketButton}>Apply filters</button>
    </form>
    <button type="button" onClick={() => drawer.current?.showModal()} className={`md:hidden ${marketButton}`}><MarketIcon name="filter" />Filters and sort</button>
    <dialog ref={drawer} aria-labelledby="catalog-filter-title" className="fixed inset-x-0 bottom-0 top-auto m-0 max-h-[90dvh] w-full max-w-none overflow-y-auto rounded-t-3xl bg-white p-5 text-[#163e35] backdrop:bg-slate-900/45">
      <div className="mb-5 flex items-center justify-between gap-3"><h2 id="catalog-filter-title" className="text-xl font-bold">Filters and sort</h2>
        <button type="button" onClick={() => drawer.current?.close()} className="min-h-11 rounded-md px-3 underline">Close</button>
      </div>
      <form action="/explore" onSubmit={submit} className="grid gap-3 sm:grid-cols-2">
        {fields()}<button className={`mt-2 sm:col-span-2 ${marketButton}`}>Apply filters</button>
      </form>
    </dialog>
  </>
}
