'use client'

import Link from 'next/link'
import { useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'
import { QuotationForm } from './quotation-form'
import type { Job } from '../services/public-marketplace'

const endpoint = '/api/marketplace/alerts'
type Preferences = { email: boolean; inApp: boolean }
type Alert = { jobId: string; title: string; district: string; createdAt: string; readAt: string | null }

export function JobAlerts() {
  const preferences = useAccountResource<Preferences | null>(endpoint + '/preferences')
  const alerts = useAccountResource<Alert[]>(endpoint)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [status, setStatus] = useState('')

  async function update(path: string, method: string, data?: Preferences) {
    setBusy(true)
    setError('')
    setStatus('')
    try {
      const result = await sessionRequest(path, method, data)
      if (!result.ok) {
        setError(await responseMessage(result))
        return
      }
      if (data) {
        preferences.reload()
        setStatus('Job alert preferences saved.')
      }
      alerts.reload()
    } catch {
      setError('Konaki could not update job alerts. Try again.')
    } finally {
      setBusy(false)
    }
  }

  function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    void update(endpoint + '/preferences', 'PUT', { email: data.has('email'), inApp: data.has('inApp') })
  }

  return <div className="space-y-4">
    <WorkspaceTitle title="Job alerts" intro="Active Pro providers can receive alerts for open jobs in their service categories and districts." />
    <Feedback text={error || preferences.error || alerts.error || status} error={!!(error || preferences.error || alerts.error)} />
    {preferences.loading && <p role="status">Loading alert preferences…</p>}
    {preferences.data === null && <Link className={action} href="/marketplace/provider">Set up your provider profile</Link>}
    {preferences.data && <form method="post" onSubmit={save} className={panel}>
      <h2 className="text-xl font-semibold text-[#163e35]">Alert preferences</h2>
      <label className="flex min-h-11 items-center gap-2"><input type="checkbox" name="email" defaultChecked={preferences.data.email} /> Matching job emails</label>
      <label className="flex min-h-11 items-center gap-2"><input type="checkbox" name="inApp" defaultChecked={preferences.data.inApp} /> Matching jobs in the workspace</label>
      <button className={action} disabled={busy}>Save preferences</button>
    </form>}
    <section className={panel}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-xl font-semibold text-[#163e35]">Matching jobs</h2>
        <Link className={quiet} href="/marketplace/jobs">Browse all open jobs</Link>
      </div>
      {alerts.loading && <p role="status">Loading job alerts…</p>}
      {alerts.data?.length === 0 && <p className="mt-3 text-sm">No matching alerts yet.</p>}
      <ul className="divide-y divide-slate-200">{alerts.data?.map(item => <li key={item.jobId} className="flex flex-wrap items-center justify-between gap-2 py-3">
        <div>
          <Link className="font-semibold text-[#163e35] underline" href={`/marketplace/opportunities/${item.jobId}`}>{item.title}</Link>
          <p className="text-sm">{item.district} · {new Date(item.createdAt).toLocaleDateString('en-LS')}{item.readAt ? '' : ' · Unread'}</p>
        </div>
        {!item.readAt && <button type="button" className={quiet} disabled={busy}
          onClick={() => void update(`${endpoint}/${item.jobId}/read`, 'POST')}>Mark as read</button>}
      </li>)}</ul>
    </section>
  </div>
}

export function MatchedOpportunity({ id }: { id: string }) {
  const resource = useAccountResource<Job>(`${endpoint}/opportunities/${id}`)
  const job = resource.data
  return <div className="mx-auto max-w-3xl space-y-4">
    <Link className={quiet} href="/marketplace/alerts">Back to job alerts</Link>
    <Feedback text={resource.loading ? 'Loading opportunity…' : resource.error ? 'This opportunity is unavailable or no longer matches your profile.' : ''} error={!!resource.error} />
    {job && <>
      <article className={panel}>
        <WorkspaceTitle title={job.title} intro={`${job.district} · ${job.postedBy}`} />
        <p className="whitespace-pre-wrap break-words">{job.description}</p>
        <p className="mt-3 text-sm">{job.budget ? `Budget M${job.budget.toFixed(2)} · ` : ''}Reply by {new Date(job.deadline).toLocaleString('en-LS')}</p>
      </article>
      <QuotationForm jobId={id} signedIn />
    </>}
  </div>
}
