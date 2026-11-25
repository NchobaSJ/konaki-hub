import Image from 'next/image'
import Link from 'next/link'
import { notFound } from 'next/navigation'
import { cookies } from 'next/headers'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { categoryName, providers } from '@/modules/marketplace/data/demo-providers'
import { marketWidth } from '@/modules/marketplace/components/market-shell'
import { Participation } from '@/modules/marketplace/components/participation'
import { MarketIcon } from '@/modules/marketplace/components/market-icons'

export default async function ProviderDetail({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params
  const provider = providers.find(item => item.slug === slug)
  if (!provider) notFound()
  const signedIn = (await cookies()).has(refreshCookie)
  return <article className={`py-8 sm:py-10 ${marketWidth}`}>
    <Link href="/explore" className="inline-flex min-h-11 items-center text-sm font-semibold text-[#163e35] underline">Back to services</Link>
    <div className="mt-4 grid gap-6 lg:grid-cols-[1.15fr_1fr] lg:items-start">
      <div className="relative aspect-[16/10] overflow-hidden rounded-2xl bg-[#e6eee8]">
        <Image src={provider.image} alt={`Illustrative image for ${categoryName(provider.category)}`} fill priority sizes="(min-width:1024px) 55vw, 100vw" className="object-cover" />
      </div>
      <div className="rounded-2xl border border-[#dce7de] p-5 sm:p-7">
        <p className="text-xs font-semibold uppercase tracking-wider text-[#386653]">{categoryName(provider.category)} · Demonstration listing</p>
        <h1 className="mt-2 text-3xl font-bold tracking-tight text-[#163e35] sm:text-4xl">{provider.name}</h1>
        <p className="mt-3 flex items-center gap-2 text-sm text-slate-600"><MarketIcon name="pin" className="size-4" />{provider.location}, {provider.district}</p>
        <p className="mt-4 text-slate-700">{provider.description}</p>
        <p className="mt-3 text-sm"><span className="mr-1 text-amber-700" aria-hidden="true">★</span>{provider.rating.toFixed(1)} · {provider.reviewCount} illustrative reviews</p>
        <div className="mt-5 flex flex-wrap items-center justify-between gap-4 border-t border-[#e2ebe5] pt-5">
          <p className="text-xl font-bold text-[#163e35]">{provider.startingPrice === null ? 'Request quote' : `From M${provider.startingPrice}`}</p>
          <Participation slug={slug} signedIn={signedIn} />
        </div>
      </div>
    </div>
    <section className="mt-8 border-t border-[#e2ebe5] pt-6">
      <h2 className="text-xl font-bold text-[#163e35]">Example services</h2>
      <ul className="mt-3 flex flex-wrap gap-2">{provider.tags.map(tag => <li key={tag} className="rounded-full bg-[#edf5ee] px-3 py-2 text-sm text-[#163e35]">{tag}</li>)}</ul>
      <p className="mt-4 text-sm text-slate-600">This fictional profile illustrates how listings will look when the provider marketplace is available.</p>
    </section>
  </article>
}
