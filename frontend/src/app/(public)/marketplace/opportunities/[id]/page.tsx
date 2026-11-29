import { cookies } from 'next/headers'
import { notFound, redirect } from 'next/navigation'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { marketWidth } from '@/modules/marketplace/components/market-shell'
import { MatchedOpportunity } from '@/modules/marketplace/components/job-alerts'

export default async function Page({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params
  if (!/^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id)) notFound()
  if (!(await cookies()).has(refreshCookie)) redirect(`/login?returnTo=${encodeURIComponent('/marketplace/opportunities/' + id)}`)
  return <section className={`${marketWidth} py-10`}><MatchedOpportunity id={id} /></section>
}
