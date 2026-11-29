'use client'

import { useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'

type Application = { id: string; kind: string; status: string; reason?: string; reviewedAt?: string; readAt?: string }
type Pending = { id: string; kind: string; name: string }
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
            {['Business registration', 'Qualification', 'Trade certificate', 'Licence'].map(kind => <option key={kind}>{kind}</option>)}
          </select></label>
          <label className="text-sm font-semibold">Document image<input className={field} name="file" type="file" accept="image/jpeg,image/png,image/webp" required /></label>
          <button className={`justify-self-start ${action}`} disabled={busy}>{busy ? 'Submitting…' : 'Apply for verified badge'}</button>
        </form>
      </details>}
  </section>
}

export function VerificationReview() {
  const queue = useAccountResource<Pending[]>('/api/marketplace/verification/queue')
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
      if (response.ok) queue.reload()
      else setError(await responseMessage(response))
    } catch { setError('Could not save the decision. Please try again.') }
    finally { setBusy(false) }
  }
  return <>
    <WorkspaceTitle title="Provider verification queue" intro="Review private evidence and record a reason for each decision." />
    <Feedback text={error || queue.error || (queue.loading ? 'Loading queue…' : '')} error={!!(error || queue.error)} />
    {queue.data?.length === 0 && <p>There are no applications waiting for review.</p>}
    <div className="grid gap-4 lg:grid-cols-2">{queue.data?.map(item => <article className={panel} key={item.id}>
      <h2 className="text-xl font-semibold">{item.name}</h2><p className="my-2 text-sm">{item.kind}</p>
      <a className={quiet} target="_blank" rel="noreferrer" href={`/api/marketplace/verification/${item.id}/evidence`}>Open evidence</a>
      <form method="post" className="mt-3 grid gap-3" onSubmit={event => void decide(event, item.id)}>
        <label className="text-sm font-semibold">Decision<select name="outcome" className={field}
          defaultValue="" required><option value="" disabled>Choose a decision</option><option>Approved</option><option>Rejected</option><option value="MoreInformation">Request more information</option></select></label>
        <label className="text-sm font-semibold">Reason<textarea name="reason" className={field} rows={3} required maxLength={800} /></label>
        <button className={`justify-self-start ${action}`} disabled={busy}>Record decision</button>
      </form>
    </article>)}</div>
  </>
}
