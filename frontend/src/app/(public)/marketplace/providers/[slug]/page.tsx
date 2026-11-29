import Image from 'next/image'
import Link from 'next/link'
import { headers } from 'next/headers'
import { notFound } from 'next/navigation'
import { publicMarketplace, type Provider, type Offering } from '@/modules/marketplace/services/public-marketplace'
import { marketWidth, marketButton } from '@/modules/marketplace/components/market-shell'
import { PublicOffering } from '@/modules/marketplace/components/public-offering'
import { ProfileShare } from '@/modules/marketplace/components/profile-share'
import { ProfilePresence } from '@/modules/marketplace/components/profile-presence'

export default async function ProviderPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params
  if (!/^[a-f0-9]{32}$/.test(slug)) notFound()
  const provider = await publicMarketplace<Provider>(`providers/${slug}`)
  if (!provider) notFound()
  const requestHeaders = await headers()
  const agent = requestHeaders.get('user-agent') ?? ''
  const mobilePhone = requestHeaders.get('sec-ch-ua-mobile') === '?1' || /iPhone|Android.*Mobile|Windows Phone/i.test(agent)
  const reviews = await publicMarketplace<{ count: number; average: number | null; reviews: {
    rating: number; comment: string; response: string | null; createdAt: string; author: string
  }[] }>(`providers/${provider.id}/reviews`).catch(() => null)
  const photos = await publicMarketplace<{ id: string; purpose: string }[]>(`providers/${provider.id}/photos`).catch(() => null)
  const offerings = await publicMarketplace<Offering[]>(`providers/${provider.id}/offerings`).catch(() => null)
  const cover = photos?.find(photo => photo.purpose === 'cover')
  const avatar = photos?.find(photo => photo.purpose === 'profile')
  const portfolio = photos?.filter(photo => photo.purpose === 'portfolio') ?? []
  return <article className={`${marketWidth} py-12`}>
    <ProfilePresence providerId={provider.id} />
    {cover && <div className="relative mb-7 aspect-[3/1] overflow-hidden rounded-2xl bg-slate-100">
      <Image src={`/api/marketplace/photos/${cover.id}/public`} fill sizes="90vw" className="object-cover" alt="Provider cover photograph" unoptimized />
    </div>}
    {avatar && <Image width={112} height={112} src={`/api/marketplace/photos/${avatar.id}/public?thumbnail=true`}
      className="mb-4 aspect-square rounded-xl object-cover" alt="Provider profile photo or logo" unoptimized />}
    <p className="text-sm font-semibold text-[#163e35]">{provider.type}</p>
    <h1 className="mt-2 text-4xl font-bold text-[#163e35]">{provider.name}</h1>
    {provider.isVerified && <p className="mt-2 inline-block rounded-full bg-emerald-100 px-3 py-1 text-sm font-semibold text-emerald-950">Verified provider</p>}
    <p className="mt-3 text-xl text-slate-700">{provider.headline}</p>
    <p className="my-6 max-w-3xl whitespace-pre-wrap break-words text-slate-700">{provider.description}</p>
    <p className="mb-2 text-lg font-semibold text-[#163e35]">Based in {provider.district}</p>
    <p className="mb-6 text-sm">Service districts · {[provider.district, ...provider.serviceAreas.filter(area => area !== provider.district)].join(', ')}</p>
    <div className="flex flex-wrap gap-3">
      <Link className={marketButton} href={`/marketplace/request?provider=${provider.slug}`}>Send a private request</Link>
      {provider.businessEmail && <a href={`mailto:${encodeURIComponent(provider.businessEmail).replace('%40', '@')}`} className={marketButton}>{provider.businessEmail}</a>}
      {provider.businessPhone && mobilePhone && <a href={`tel:${provider.businessPhone}`} className={marketButton}>Call now</a>}
      {provider.businessPhone && provider.supportsWhatsApp && <a
        href={`https://wa.me/${provider.businessPhone.replace(/^\+/, '')}`} className={marketButton} target="_blank" rel="noopener noreferrer">Chat on WhatsApp</a>}
      {provider.facebookUrl && <a href={provider.facebookUrl} className={marketButton} target="_blank" rel="noopener noreferrer">Visit Facebook</a>}
    </div>
    {provider.businessPhone && <p className="mt-2 text-sm">Business phone · {provider.businessPhone}</p>}
    <ProfileShare name={provider.name} slug={provider.slug} />
    {([['listing', 'Services'], ['project', 'Portfolio projects']] as const).map(([kind,title]) => {
      const entries = offerings?.filter(item => item.kind === kind) ?? []
      return entries.length > 0 && <section className="mt-8" key={kind}><h2 className="mb-4 text-2xl font-bold text-[#163e35]">{title}</h2>
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{entries.map(item => <PublicOffering key={item.id} item={item} />)}</div></section>
    })}
    {portfolio.length > 0 && <section className="mt-8"><h2 className="mb-4 text-2xl font-bold text-[#163e35]">Portfolio</h2>
      <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{portfolio.map((photo, index) => <li key={photo.id}>
        <a href={`/api/marketplace/photos/${photo.id}/public`} className="relative block aspect-video overflow-hidden rounded-xl bg-slate-100">
          <Image src={`/api/marketplace/photos/${photo.id}/public?thumbnail=true`} fill sizes="(max-width: 640px) 100vw, 32vw"
            className="object-cover" alt={`Portfolio photo ${index + 1}`} unoptimized />
        </a>
      </li>)}</ul>
    </section>}
    <section className="mt-8">
      <h2 className="mb-3 text-2xl font-bold text-[#163e35]">Customer reviews</h2>
      {reviews?.count ? <p>{reviews.average?.toFixed(1)} out of 5 · {reviews.count} {reviews.count === 1 ? 'review' : 'reviews'}</p> :
        <p>{reviews ? 'No reviews yet.' : 'Reviews are temporarily unavailable.'}</p>}
      <ul className="mt-4 space-y-3">{reviews?.reviews.map((review, index) => <li key={index} className="rounded-xl border border-slate-200 p-4">
        <p className="font-semibold">{review.rating}/5 · {review.author}</p>
        <p className="mt-2 whitespace-pre-wrap break-words">{review.comment}</p>
        {review.response && <p className="mt-3 whitespace-pre-wrap break-words"><strong>Provider response</strong> · {review.response}</p>}
      </li>)}</ul>
    </section>
  </article>
}
