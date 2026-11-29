import Link from 'next/link'
import { publicMarketplace, type Provider } from '@/modules/marketplace/services/public-marketplace'
import { categories, districts } from '@/modules/marketplace/data/demo-providers'
import { marketWidth, marketButton } from '@/modules/marketplace/components/market-shell'

export default async function Providers({ searchParams }: { searchParams: Promise<{ district?: string; category?: string; search?: string; page?: string }> }) {
  const values = await searchParams
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(values)) if (typeof value === 'string') query.set(key, value)
  const providers = await publicMarketplace<Provider[]>(`providers?${query}`).catch(() => null)
  const page = Math.max(1, Number(values.page) || 1)
  function pageLink(index: number) {
    const next = new URLSearchParams(query)
    next.set('page', String(index))
    return `/marketplace/providers?${next}`
  }
  return <section className={`${marketWidth} py-10`}>
    <h1 className="text-4xl font-bold text-[#163e35]">Find a service provider</h1>
    <p className="mt-2 text-slate-600">Browse published profiles and call providers who share a business number.</p>
    <form className="my-6 grid gap-3 rounded-xl border border-slate-200 bg-slate-50 p-4 md:grid-cols-4">
      <input aria-label="Search providers" name="search" maxLength={100} defaultValue={values.search} placeholder="Business or service" className="min-h-12 rounded border bg-white px-3" />
      <select aria-label="Category" name="category" defaultValue={values.category ?? ''} className="min-h-12 rounded border bg-white px-3"><option value="">All categories</option>{categories.map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select>
      <select aria-label="District" name="district" defaultValue={values.district ?? ''} className="min-h-12 rounded border bg-white px-3"><option value="">All districts</option>{districts.map(district => <option key={district}>{district}</option>)}</select>
      <button className={marketButton}>Search providers</button>
    </form>
    {!providers ? <p>Provider listings are temporarily unavailable.</p> : providers.length === 0 ? <p>No published providers match this search.</p>
      : <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{providers.map(provider => <article className="rounded-xl border border-slate-200 p-5" key={provider.id}>
        <p className="text-sm text-slate-600">{provider.district} · {provider.type}</p>
        <h2 className="mt-2 text-xl font-semibold text-[#163e35]">{provider.name}</h2><p className="my-2 text-sm">{provider.headline}</p>
        <Link className="inline-flex min-h-11 items-center font-semibold text-[#163e35] underline" href={`/marketplace/providers/${provider.slug}`}>View provider profile</Link>
      </article>)}</div>}
    <nav aria-label="Provider pages" className="mt-5 flex gap-4">{page > 1 && <Link className={marketButton} href={pageLink(page - 1)}>Previous</Link>}
      {providers?.length === 24 && <Link className={marketButton} href={pageLink(page + 1)}>Next</Link>}</nav>
  </section>
}
