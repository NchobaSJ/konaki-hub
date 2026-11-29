import Link from 'next/link'
import { PublicOffering } from '@/modules/marketplace/components/public-offering'
import { marketButton, marketWidth } from '@/modules/marketplace/components/market-shell'
import { categories, districts } from '@/modules/marketplace/data/demo-providers'
import { publicMarketplace, type Offering } from '@/modules/marketplace/services/public-marketplace'

export default async function Listings({ searchParams }: { searchParams: Promise<{ category?: string; district?: string; page?: string }> }) {
  const values = await searchParams
  const category = typeof values.category === 'string' ? values.category : ''
  const district = typeof values.district === 'string' ? values.district : ''
  const page = Math.max(1, Math.min(10000, parseInt(values.page ?? '1', 10) || 1))
  function query(index: number) { return new URLSearchParams({ category, district, page: String(index) }).toString() }
  const listings = await publicMarketplace<Offering[]>(`listings?${query(page)}`).catch(() => null)
  return <section className={`${marketWidth} py-10`}>
    <h1 className="text-4xl font-bold text-[#163e35]">Service listings</h1>
    <form className="my-5 flex flex-wrap gap-2">
      <select aria-label="Category" name="category" defaultValue={category} className="min-h-11 rounded border px-3"><option value="">All categories</option>{categories.map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select>
      <select aria-label="District" name="district" defaultValue={district} className="min-h-11 rounded border px-3"><option value="">All districts</option>{districts.map(value => <option key={value}>{value}</option>)}</select>
      <button className={marketButton}>Filter services</button>
    </form>
    {!listings ? <p>Listings are temporarily unavailable.</p> : !listings.length ? <p>No published services match these filters.</p>
      : <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{listings.map(item => <PublicOffering key={item.id} item={item} />)}</div>}
    <nav className="mt-5 flex gap-3" aria-label="Listing pages">{page > 1 && <Link className={marketButton} href={`?${query(page-1)}`}>Previous</Link>}
      {listings?.length === 24 && <Link className={marketButton} href={`?${query(page+1)}`}>Next</Link>}</nav>
  </section>
}
