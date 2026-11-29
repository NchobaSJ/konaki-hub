import Image from 'next/image'
import Link from 'next/link'
import { categories, districts, providers } from '../data/demo-providers'
import { marketButton, MarketSection, marketWidth } from './market-shell'
import { MarketIcon } from './market-icons'
import { ProviderGrid } from './provider-card'

export function CategoryGrid() {
  return <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 md:grid-cols-5">
    {categories.map(([key, label, icon]) => <Link key={key} href={`/explore?category=${key}`}
      className="flex min-h-[76px] flex-col items-center justify-center gap-2 rounded-xl border border-[#dee8e1] bg-white p-3 text-center text-xs font-semibold text-[#163e35] hover:border-[#79a18d] hover:bg-[#f4f8f5] focus-visible:outline-2">
      <MarketIcon name={icon} className="size-[23px]" />{label}
    </Link>)}
  </div>
}

export function PublicHome() {
  return <>
    <section className="border-b border-[#e0ebe5] bg-[#eaf3ed]">
      <div className={`grid gap-7 py-9 sm:py-11 lg:grid-cols-[minmax(0,0.91fr)_minmax(0,1.09fr)] lg:items-center lg:gap-10 lg:py-14 ${marketWidth}`}>
        <div>
          <p className="text-xs font-bold uppercase tracking-[0.16em] text-[#386653]">Your local service marketplace</p>
          <h1 className="mt-3 max-w-[12ch] text-[clamp(2.15rem,5vw,4.15rem)] font-bold leading-[1.02] tracking-[-0.055em] text-[#163e35]">Find the right people for every job.</h1>
          <p className="mt-4 max-w-lg text-[15px] leading-relaxed text-[#415e51] sm:text-base">Discover skilled professionals and everyday services across Lesotho.</p>
          <div className="relative mt-5 aspect-[16/9] overflow-hidden rounded-2xl bg-[#cdded1] lg:hidden">
            <Image src="/marketplace/lesotho-trades.webp" alt="Illustration of tradespeople working on a home renovation in Lesotho" fill priority sizes="(max-width: 1023px) 100vw, 1px" className="object-cover" />
          </div>
          <form action="/explore" className="mt-6 grid min-w-0 gap-2 rounded-2xl border border-[#dce9e1] bg-white p-2 sm:grid-cols-[minmax(0,1fr)_auto]">
            <label className="flex min-h-11 items-center gap-2 rounded-lg border border-[#e0e8e3] px-3 sm:col-span-2">
              <MarketIcon name="search" className="size-4 shrink-0 text-[#386653]" />
              <span className="sr-only">What service are you looking for?</span><input name="q" className="min-w-0 flex-1 text-sm outline-none" placeholder="What service are you looking for?" maxLength={100} />
            </label>
            <label className="flex min-h-12 min-w-0 items-center gap-2 px-2 text-sm text-[#163e35]">
              <MarketIcon name="pin" className="size-4 shrink-0" /><span className="sr-only">District</span>
              <select name="district" className="w-full bg-white"><option value="">All of Lesotho</option>{districts.map(district => <option key={district}>{district}</option>)}</select>
            </label>
            <button className={marketButton}>Explore Services <MarketIcon name="arrow" className="size-4" /></button>
          </form>
          <div className="mt-2 flex flex-wrap items-center gap-x-3 text-xs text-[#415e51]">
            <span className="font-semibold">Popular</span>{['Electricians','Plumbers','IT support','Cleaning services'].map(term =>
              <Link key={term} href={`/explore?q=${encodeURIComponent(term)}`} className="inline-flex min-h-9 items-center underline decoration-[#778e80] underline-offset-3">{term}</Link>)}
          </div>
        </div>
        <figure className="relative hidden min-h-[480px] self-stretch overflow-hidden rounded-3xl bg-[#cdded1] lg:block">
          <Image src="/marketplace/lesotho-trades.webp" alt="Illustration of tradespeople working on a home renovation in Lesotho" fill priority sizes="(min-width: 1024px) 55vw, 1px" className="object-cover object-center" />
        </figure>
      </div>
    </section>
    <MarketSection title="Connect with local providers"><div className="flex flex-wrap gap-3"><Link className={marketButton} href="/marketplace/providers">Browse published providers</Link><Link className={marketButton} href="/marketplace/listings">Browse services</Link><Link className={marketButton} href="/marketplace/jobs">Browse jobs</Link></div></MarketSection>
    <MarketSection title="Explore by category"><CategoryGrid /></MarketSection>
    <MarketSection title="Featured services" action={<Link href="/explore" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-[#163e35] hover:underline">View all <MarketIcon name="arrow" className="size-4" /></Link>}>
      <p className="mb-4 text-sm text-slate-600">Demonstration listings with fictional providers, ratings and prices.</p>
      <ProviderGrid items={providers.filter(provider => provider.featured)} />
    </MarketSection>
    <MarketSection title="Find services by district">
      <div className="flex flex-wrap gap-2">{districts.map(district => <Link key={district} href={`/explore?district=${encodeURIComponent(district)}`}
        className="flex min-h-11 items-center gap-2 rounded-lg border border-[#dce7df] px-3 text-sm font-semibold text-[#163e35] hover:bg-[#eaf3ed]">
        <MarketIcon name="pin" className="size-4" />{district}
      </Link>)}</div>
    </MarketSection>
    <section className="bg-[#f2f7f3]"><MarketSection title="How Konaki works">
      <ol className="grid gap-4 md:grid-cols-3">
        {[
          ['Explore services','Search by service or district and see what is available.'],
          ['Find a professional','Compare listings and open the profiles that interest you.'],
          ['Create an account','Join when you’re ready to participate. Booking and requests are coming later.'],
        ].map(([title, description], index) => <li key={title} className="rounded-2xl border border-[#dfe9e2] bg-white p-5">
          <span className="grid size-9 place-items-center rounded-full bg-[#e6f0e8] text-sm font-bold text-[#163e35]">{index + 1}</span>
          <h3 className="mt-3 font-bold text-[#163e35]">{title}</h3><p className="mt-1 text-sm text-slate-600">{description}</p>
        </li>)}
      </ol>
    </MarketSection></section>
    <MarketSection title="Ready to get started?">
      <div className="flex flex-wrap items-center justify-between gap-4"><p className="text-sm text-slate-600">Create your free Konaki account when you are ready.</p><Link href="/register" className={marketButton}>Create an account <MarketIcon name="arrow" className="size-4" /></Link></div>
    </MarketSection>
  </>
}
