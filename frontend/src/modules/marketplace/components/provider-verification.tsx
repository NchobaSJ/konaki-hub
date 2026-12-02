'use client'

import { useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'
import type { Page } from '@/modules/identity/types/account'
import { ReviewPagination } from './review-pagination'

type Application = { id: string; kind: string; status: string; reason?: string; reviewedAt?: string; readAt?: string }
type Pending = { id: string; kind: string; name: string; district: string; submittedAt: string }
const evidenceTypes = ['Business registration', 'Qualification', 'Trade certificate', 'Licence']
const outcomes: Record<string, string> = {
  Pending: 'Awaiting review', Approved: 'Approved', Rejected: 'Rejected', MoreInformation: 'More information required',
}

export function ProviderVerification({ providerId }: { providerId: string }) {
  const path = `/api/marketplace/providers/${providerId}/verification`
  const history = useAccountResource<Application[]>(path)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const form = event.currentTarget
    const data = new FormData(form)
    setBusy(true); setError('')
    const upload = () => fetch(path, { method: 'POST', body: data, headers: { 'X-Konaki-Action': '1' } })
    try {
      let response = await upload()
      if (response.status === 401 && (await sessionRequest('/api/auth/me')).ok) response = await upload()
      if (response.ok) { form.reset(); history.reload() }
      else setError(await responseMessage(response))
    } catch { setError('The submission failed. Please try again.') }
    finally { setBusy(false) }
  }
  async function markRead(id: string) {
    try {
      const response = await sessionRequest(`/api/marketplace/verification/${id}/read`, 'POST')
      if (response.ok) history.reload()
      else setError(await responseMessage(response))
    } catch { setError('Could not mark the update as read.') }
  }

  return <section className={`mt-4 ${panel}`}>
    <h2 className="text-xl font-semibold text-[#163e35]">Verified provider badge (optional)</h2>
    <p className="my-3 text-sm text-slate-600">Your profile can be published without evidence. To earn the verified badge, submit a document for private review.</p>
    <Feedback text={error || history.error || (history.loading ? 'Loading history…' : '')} error={!!(error || history.error)} />
    <ul className="my-3 space-y-3">{history.data?.map(item => <li key={item.id} className="rounded-lg border p-3 text-sm">
      <p className="font-semibold">{item.kind} · {outcomes[item.status]}</p>
      {item.reason && <p className="mt-1 whitespace-pre-wrap break-words">{item.reason}</p>}
      {!!item.reviewedAt && !item.readAt && <button className={`mt-2 ${quiet}`} onClick={() => void markRead(item.id)}>Mark decision as read</button>}
    </li>)}</ul>
    {history.data && !history.data.some(item => item.status === 'Pending') &&
      <details>
        <summary className="cursor-pointer font-semibold text-[#163e35]">Apply for a verified badge</summary>
        <form method="post" encType="multipart/form-data" onSubmit={submit} className="mt-3 grid gap-3 sm:grid-cols-2">
          <label className="text-sm font-semibold">Evidence type<select name="kind" className={field} defaultValue="" required>
            <option value="" disabled>Choose an evidence type</option>
            {evidenceTypes.map(kind => <option key={kind}>{kind}</option>)}
          </select></label>
          <label className="text-sm font-semibold">Document image<input className={field} name="file" type="file" accept="image/jpeg,image/png,image/webp" required /></label>
          <button className={`justify-self-start ${action}`} disabled={busy}>{busy ? 'Submitting…' : 'Apply for verified badge'}</button>
        </form>
      </details>}
  </section>
}

export function VerificationReview() {
  const [page, setPage] = useState(1)
  const [filter, setFilter] = useState('')
  const [selected, setSelected] = useState<string>()
  const queue = useAccountResource<Page<Pending>>(`/api/marketplace/verification/queue?page=${page}&${filter}`)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  async function decide(event: FormEvent<HTMLFormElement>, id: string) {
    event.preventDefault()
    if (busy) return
    const data = new FormData(event.currentTarget)
    setBusy(true); setError('')
    try {
      const response = await sessionRequest(`/api/marketplace/verification/${id}/decision`, 'POST',
        { outcome: data.get('outcome'), reason: data.get('reason') })
      if (response.ok) {
        setSelected(undefined)
        if (page > 1 && queue.data?.items.length === 1) setPage(page - 1)
        else queue.reload()
      }
      else setError(await responseMessage(response))
    } catch { setError('Could not save the decision. Please try again.') }
    finally { setBusy(false) }
  }
  return <>
    <WorkspaceTitle title="Provider verification queue" intro="Review private evidence and record a reason for each decision." />
    <form className={`${panel} mb-4 flex flex-wrap items-end gap-3`} onSubmit={event => {
      event.preventDefault()
      const data = new FormData(event.currentTarget)
      setFilter(new URLSearchParams({ search: String(data.get('search')).trim(), kind: String(data.get('kind')) }).toString())
      setSelected(undefined)
      setError('')
      setPage(1)
    }}>
      <label className="min-w-40 flex-1 text-sm font-semibold">Search providers<input type="search" name="search" className={field} maxLength={160} /></label>
      <label className="text-sm font-semibold">Evidence type<select className={field} name="kind">
        <option value="">All evidence types</option>{evidenceTypes.map(kind => <option key={kind}>{kind}</option>)}
      </select></label>
      <button className={action}>Search</button>
    </form>
    <Feedback text={queue.error || (queue.loading ? 'Loading applications…' : '')} error={!!queue.error} />
    {queue.data?.items.length === 0 && <p className="text-sm text-slate-600">No applications on this page match your filters.</p>}
    <ul className="divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white">{queue.data?.items.map(item => <li key={item.id}>
      <button type="button" aria-expanded={selected === item.id} onClick={() => {
        setError('')
        setSelected(current => current === item.id ? undefined : item.id)
      }} className="flex w-full flex-wrap items-start justify-between gap-2 px-4 py-3 text-left hover:bg-emerald-50 focus-visible:outline-2 focus-visible:-outline-offset-2">
        <span className="min-w-0 break-words"><strong className="block text-[#163e35]">{item.name}</strong>
          <span className="text-sm text-slate-600">{item.kind} · {item.district}</span>
        </span>
        <time dateTime={item.submittedAt} className="text-sm text-slate-700">{new Date(item.submittedAt).toLocaleDateString('en-LS')}</time>
      </button>
      {selected === item.id && <div className="border-t border-slate-200 bg-slate-50 p-4">
      <a className={quiet} target="_blank" rel="noreferrer" href={`/api/marketplace/verification/${item.id}/evidence`}>Open evidence</a>
      <form method="post" className="mt-3 grid max-w-xl gap-3" onSubmit={event => void decide(event, item.id)}>
        <label className="text-sm font-semibold">Decision<select name="outcome" className={field}
          defaultValue="" required><option value="" disabled>Choose a decision</option><option>Approved</option><option>Rejected</option><option value="MoreInformation">Request more information</option></select></label>
        <label className="text-sm font-semibold">Reason<textarea name="reason" className={field} rows={3} required maxLength={800} /></label>
        <Feedback text={error} error />
        <button className={`justify-self-start ${action}`} disabled={busy}>Record decision</button>
      </form>
      </div>}
    </li>)}</ul>
    {queue.data && <ReviewPagination page={page} total={queue.data.total} onPage={value => { setSelected(undefined); setPage(value) }} />}
  </>
}
