import { cookies } from 'next/headers'
import { notFound } from 'next/navigation'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { publicMarketplace, type Job } from '@/modules/marketplace/services/public-marketplace'
import { marketWidth } from '@/modules/marketplace/components/market-shell'
import { CustomerContact, OpportunityPhotos } from '@/modules/marketplace/components/job-contact-preferences'
import { QuotationForm } from '@/modules/marketplace/components/quotation-form'

export default async function JobPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params
  if (!/^[0-9a-f-]{36}$/i.test(id)) notFound()
  const job = await publicMarketplace<Job>(`jobs/${id}`)
  if (!job) notFound()
  const signedIn = (await cookies()).has(refreshCookie)
  return <section className={`${marketWidth} grid items-start gap-8 py-12 lg:grid-cols-[1fr_375px]`}>
    <article><p className="text-sm font-semibold text-[#163e35]">{job.postedBy} · {job.district}</p>
      <h1 className="my-3 text-4xl font-bold text-[#163e35]">{job.title}</h1>
      <p className="whitespace-pre-wrap break-words">{job.description}</p>
      <p className="mt-5 text-sm">Budget · {job.budget === null ? 'Open to quotations' : `M${job.budget}`}</p>
      <p className="mt-1 text-sm">Deadline · {new Intl.DateTimeFormat('en-LS', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Maseru' }).format(new Date(job.deadline))}</p>
      {signedIn && <OpportunityPhotos key={id} id={id} />}
    </article>
    <aside>{signedIn && <CustomerContact key={id} id={id} />}<QuotationForm jobId={id} signedIn={signedIn} /></aside>
  </section>
}
