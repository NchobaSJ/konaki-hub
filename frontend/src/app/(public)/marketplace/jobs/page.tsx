import Link from 'next/link'
import { publicMarketplace, type Job } from '@/modules/marketplace/services/public-marketplace'
import { marketWidth, marketButton } from '@/modules/marketplace/components/market-shell'

export default async function Jobs({ searchParams }: { searchParams: Promise<{ page?: string }> }) {
  const page = Math.max(1, Math.min(10000, Number((await searchParams).page) || 1))
  const jobs = await publicMarketplace<Job[]>(`jobs?page=${page}`).catch(() => null)
  return <section className={`${marketWidth} py-10`}>
    <div className="flex flex-wrap items-center justify-between gap-4"><h1 className="text-4xl font-bold text-[#163e35]">Marketplace job board</h1>
      <Link href="/marketplace/my-jobs" className={marketButton}>Post a job</Link></div>
    <p className="mb-6 mt-2 text-slate-600">Customers’ identities and contact details stay private.</p>
    {!jobs ? <p>The job board is temporarily unavailable.</p> : jobs.length === 0 ? <p>No open jobs on this page.</p>
      : <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{jobs.map(job => <article className="rounded-xl border border-slate-200 p-5" key={job.id}>
        <p className="text-sm text-slate-600">{job.district} · {job.postedBy}</p><h2 className="my-2 text-lg font-semibold text-[#163e35]">{job.title}</h2>
        <p className="line-clamp-3 break-words text-sm">{job.description}</p>
        <Link href={`/marketplace/jobs/${job.id}`} className="inline-flex min-h-11 items-center font-semibold text-[#163e35] underline">See job details</Link>
      </article>)}</div>}
    <nav aria-label="Job board pages" className="mt-5 flex gap-4">{page > 1 && <Link href={`?page=${page - 1}`} className={marketButton}>Previous</Link>}
      {jobs?.length === 24 && <Link href={`?page=${page + 1}`} className={marketButton}>Next</Link>}</nav>
  </section>
}
