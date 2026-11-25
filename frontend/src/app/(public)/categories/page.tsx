import { CategoryGrid } from '@/modules/marketplace/components/public-home'
import { marketWidth } from '@/modules/marketplace/components/market-shell'

export default function CategoriesPage() {
  return <section className={`py-10 ${marketWidth}`}>
    <h1 className="text-4xl font-bold tracking-tight text-[#163e35]">Browse categories</h1>
    <p className="mb-6 mt-2 text-sm text-slate-600">Explore services from home repairs to photography.</p>
    <CategoryGrid />
  </section>
}
