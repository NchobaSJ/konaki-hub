import { notFound } from 'next/navigation'
import { PublicOffering } from '@/modules/marketplace/components/public-offering'
import { marketWidth } from '@/modules/marketplace/components/market-shell'
import { publicMarketplace, type Offering } from '@/modules/marketplace/services/public-marketplace'

export default async function Listing({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params
  if (!/^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id)) notFound()
  const item = await publicMarketplace<Offering>(`listings/${id}`)
  if (!item) notFound()
  return <section className={`${marketWidth} py-10`}><PublicOffering item={item} detail /></section>
}
