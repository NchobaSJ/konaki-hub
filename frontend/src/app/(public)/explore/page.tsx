import Link from 'next/link'
import { categories, districts, providers } from '@/modules/marketplace/data/demo-providers'
import { CatalogFilters } from '@/modules/marketplace/components/catalog-filters'
import { marketWidth } from '@/modules/marketplace/components/market-shell'
import { ProviderGrid } from '@/modules/marketplace/components/provider-card'

type Params = Record<string, string | string[] | undefined>

export default async function ExplorePage({ searchParams }: { searchParams: Promise<Params> }) {
  const params = await searchParams
  const value = (key: string) => typeof params[key] === 'string' ? params[key].trim().slice(0, 100) : ''
  const choose = (key: string, allowed: readonly string[]) => allowed.includes(value(key)) ? value(key) : ''
  const filters = {
    q: value('q'), category: choose('category', categories.map(([key]) => key)),
    district: choose('district', districts), price: choose('price', ['200','300','500']),
    rating: choose('rating',['4.7','4.8','4.9']), sort: choose('sort',['price-asc','price-desc','rating','name']),
  }
  const words = filters.q.toLowerCase().split(/\s+/).filter(Boolean)
  const items = providers.filter(item => {
    const text = [item.name,item.description,item.location,item.district,...item.tags,
      categories.find(([key]) => key === item.category)?.[1] ?? ''].join(' ').toLowerCase()
    return words.every(word => text.includes(word))
      && (!filters.category || item.category === filters.category)
      && (!filters.district || item.district === filters.district)
      && (!filters.price || item.startingPrice !== null && item.startingPrice <= Number(filters.price))
      && (!filters.rating || item.rating >= Number(filters.rating))
  }).sort((a,b) => {
    if (filters.sort === 'name') return a.name.localeCompare(b.name)
    if (filters.sort === 'rating') return b.rating - a.rating || b.reviewCount - a.reviewCount
    if (filters.sort.startsWith('price')) {
      if (a.startingPrice === null) return b.startingPrice === null ? 0 : 1
      if (b.startingPrice === null) return -1
      const difference = a.startingPrice - b.startingPrice
      return filters.sort === 'price-desc' ? -difference : difference
    }
    return Number(b.featured) - Number(a.featured)
  })

  return <section className={`py-10 ${marketWidth}`}>
    <h1 className="text-4xl font-bold tracking-tight text-[#163e35]">Explore services</h1>
    <p className="mb-6 mt-2 text-sm text-slate-600">Browse fictional demonstration providers across Lesotho. Prices and reviews are illustrative.</p>
    <CatalogFilters filters={filters} />
    <div className="my-5 flex flex-wrap items-center justify-between gap-2 text-sm">
      <p><strong>{items.length}</strong> {items.length === 1 ? 'listing' : 'listings'}{filters.q && <> for <strong>{filters.q}</strong></>}</p>
      {Object.values(filters).some(Boolean) && <Link href="/explore" className="inline-flex min-h-11 items-center font-semibold text-[#163e35] underline">Reset filters</Link>}
    </div>
    {items.length ? <ProviderGrid items={items} /> : <div className="rounded-xl border border-dashed border-[#a9bdb0] bg-[#f4f8f5] p-8 text-center">
      <h2 className="text-xl font-bold text-[#163e35]">No listings match your search</h2>
      <p className="mt-2 text-sm text-slate-600">Try a different district, service or price range.</p>
      <Link href="/explore" className="mt-3 inline-flex min-h-11 items-center font-semibold text-[#163e35] underline">Show all services</Link>
    </div>}
  </section>
}
