import Image from 'next/image'
import Link from 'next/link'
import { categoryName, type DemoProvider } from '../data/demo-providers'
import { MarketIcon } from './market-icons'

export function ProviderCard({ provider }: { provider: DemoProvider }) {
  return <article className="group flex min-w-0 flex-col overflow-hidden rounded-2xl border border-[#dfe6e1] bg-white hover:border-[#9eb9aa]">
    <Link href={`/providers/demo/${provider.slug}`} aria-label={`View ${provider.name}`} className="relative block aspect-[16/10] w-full overflow-hidden bg-[#e6eee8] focus-visible:outline-3 focus-visible:outline-offset-[-4px]">
      <Image src={provider.image} alt="" fill sizes="(max-width: 640px) 100vw, (max-width: 1024px) 50vw, 25vw" className="object-cover motion-safe:transition-transform group-hover:scale-[1.025]" />
      {provider.isDemoVerified && <span className="absolute left-3 top-3 rounded-full bg-white/95 px-2.5 py-1 text-xs font-semibold text-[#163e35]">Demo badge</span>}
    </Link>
    <div className="flex flex-1 flex-col px-4 pb-4 pt-3">
      <p className="text-xs font-medium text-slate-600">{categoryName(provider.category)}</p>
      <h3 className="mt-1 text-base font-bold leading-snug text-[#162620]">{provider.name}</h3>
      <p className="mb-3 mt-2 line-clamp-2 text-sm leading-relaxed text-slate-600">{provider.description}</p>
      <p className="mt-auto flex items-center gap-1.5 text-xs text-slate-700"><MarketIcon name="pin" className="size-4" />{provider.district}</p>
      <p className="mt-2 text-xs text-slate-700"><span aria-hidden="true" className="mr-1 text-base leading-none text-amber-700">★</span>
        <strong>{provider.rating.toFixed(1)}</strong> ({provider.reviewCount} demo reviews)</p>
      <div className="mt-3 flex flex-wrap items-end justify-between gap-1 border-t border-[#e5eae6] pt-2">
        <div>{provider.startingPrice !== null && <p className="text-xs text-slate-600">Starting from</p>}
          <p className="text-xl font-bold text-[#163e35]">{provider.startingPrice === null ? 'Request quote' : `M${provider.startingPrice}`}</p></div>
        <Link href={`/providers/demo/${provider.slug}`} className="inline-flex min-h-11 items-center gap-1 text-xs font-bold text-[#163e35] hover:underline">View profile <MarketIcon name="arrow" className="size-4" /></Link>
      </div>
    </div>
  </article>
}

export function ProviderGrid({ items }: { items: DemoProvider[] }) {
  return <div className="grid gap-4 min-[420px]:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">{items.map(provider => <ProviderCard key={provider.id} provider={provider} />)}</div>
}
