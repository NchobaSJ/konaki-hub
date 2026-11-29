import { cookies } from 'next/headers'
import { notFound, redirect } from 'next/navigation'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { publicMarketplace, type Offering, type Provider } from '@/modules/marketplace/services/public-marketplace'
import { marketWidth } from '@/modules/marketplace/components/market-shell'
import { DirectRequestForm } from '@/modules/marketplace/components/direct-requests'

export default async function Page({ searchParams }: { searchParams: Promise<{ listing?: string; provider?: string }> }) {
  const { listing, provider } = await searchParams
  if (listing && provider) notFound()
  const listingId = typeof listing === 'string' && /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(listing) ? listing : undefined
  const providerSlug = typeof provider === 'string' && /^[a-f0-9]{32}$/.test(provider) ? provider : undefined
  if (!listingId && !providerSlug) notFound()
  if (!(await cookies()).has(refreshCookie)) {
    const target = listingId ? `listing=${listingId}` : `provider=${providerSlug}`
    redirect(`/login?returnTo=${encodeURIComponent('/marketplace/request?' + target)}`)
  }
  const service = listingId ? await publicMarketplace<Offering>(`listings/${listingId}`) : null
  const profile = providerSlug ? await publicMarketplace<Provider>(`providers/${providerSlug}`) : null
  if (!service && !profile) notFound()
  return <section className={`${marketWidth} py-10`}>
    <DirectRequestForm service={service?.title} listingId={service?.id} providerId={profile?.id}
      providerName={service?.providerName ?? profile?.name ?? ''} />
  </section>
}
