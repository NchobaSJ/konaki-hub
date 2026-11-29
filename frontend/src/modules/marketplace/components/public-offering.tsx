import Link from 'next/link'
import Image from 'next/image'
import type { Offering } from '../services/public-marketplace'
import { marketButton } from './market-shell'

export function PublicOffering({ item, detail = false }: { item: Offering; detail?: boolean }) {
  const price = item.price == null ? 'Request quotation' :
    `${item.pricing === 'StartingFrom' ? 'From ' : ''}M${item.price}${item.pricing === 'Hourly' ? ' per hour' : item.pricing === 'Daily' ? ' per day' : ''}`
  return <article className="rounded-xl border border-slate-200 p-5">
    {!!item.photoIds.length && <div className={`mb-4 grid gap-3 ${detail ? 'sm:grid-cols-2 lg:grid-cols-3' : ''}`}>
      {(detail ? item.photoIds : item.photoIds.slice(0,1)).map((id,index) => <div key={id} className="relative aspect-video overflow-hidden rounded-lg bg-slate-100">
        <Image src={`/api/marketplace/photos/${id}/public?thumbnail=${!detail}`} alt={`Photo ${index + 1} for ${item.title}`}
          fill className="object-cover" sizes="(max-width: 640px) 100vw, 32vw" unoptimized /></div>)}
    </div>}
    {detail ? <h1 className="text-4xl font-bold text-[#163e35]">{item.title}</h1> : <h3 className="text-xl font-semibold text-[#163e35]">{item.title}</h3>}
    <p className="mt-2 whitespace-pre-wrap break-words text-sm">{item.description}</p>
    {item.kind === 'listing' && <>
      <p className="mt-3 text-sm font-semibold">{price} · {item.district}{item.duration && ` · ${item.duration}`}</p>
      {detail && <p className="mt-2 text-sm">{item.delivery === 'Both' ? 'On site or remote' : item.delivery === 'Remote' ? 'Remote' : 'On site'}</p>}
      <div className="mt-4 flex flex-wrap gap-3">
        {!detail && <Link className={marketButton} href={`/marketplace/listings/${item.id}`}>View service</Link>}
        {detail && <Link className={marketButton} href={`/marketplace/request?listing=${item.id}`}>Request this service</Link>}
        {detail && item.businessPhone && <a className={marketButton} href={`tel:${item.businessPhone}`}>Call {item.businessPhone}</a>}
        {detail && <Link className="inline-flex min-h-11 items-center font-semibold text-[#163e35] underline" href={`/marketplace/providers/${item.providerSlug}`}>{item.providerName}</Link>}
      </div>
    </>}
  </article>
}
