'use client'

import Link from 'next/link'
import { useRouter } from 'next/navigation'
import { useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'
import { districts } from '../data/demo-providers'
import { QuotationForm } from './quotation-form'

const endpoint = '/api/marketplace/service-requests'
const path = '/marketplace/requests'
const labels = { Quotation: 'Quotation', Booking: 'Booking enquiry', Custom: 'Custom service' }

type Request = {
  id: string; title: string; description: string; district: string; budget: number | null; deadline: string
  requestType: keyof typeof labels; sent: boolean; status: string; providerName: string; providerSlug: string | null
  businessPhone: string | null; listingTitle: string | null
  quote: { id: string; amount: number; description: string; status: string } | null
}

export function DirectRequestForm({ providerId, listingId, providerName, service }: {
  providerId?: string; listingId?: string; providerName: string; service?: string
}) {
  const router = useRouter()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const deadline = new Date(String(data.get('deadline')))
    if (!Number.isFinite(deadline.getTime()) || deadline <= new Date()) {
      setError('Choose a future reply deadline.')
      return
    }
    setBusy(true)
    setError('')
    try {
      const result = await sessionRequest(endpoint, 'POST', {
        providerId, listingId, requestType: data.get('requestType'), title: data.get('title'),
        description: data.get('description'), district: data.get('district'),
        budget: data.get('budget') ? Number(data.get('budget')) : null, deadline: deadline.toISOString(),
      })
      if (result.ok) {
        const { id } = await result.json()
        router.push(`${path}/${id}`)
        return
      }
      setError(await responseMessage(result))
    } catch {
      setError('Konaki could not send your request. Try again.')
    }
    setBusy(false)
  }

  return <div className="mx-auto max-w-2xl">
    <WorkspaceTitle title="Send a private request" intro={service ? `${service} · ${providerName}` : providerName} />
    <form method="post" className={`${panel} grid gap-4`} onSubmit={submit}>
      <p className="text-sm">Only you and the selected provider can open this request. Leave out your name, contact details and exact address.</p>
      <label className="text-sm font-semibold">Request type<select className={field} name="requestType">
        {Object.entries(labels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
      </select></label>
      <label className="text-sm font-semibold">Title<input className={field} name="title" required maxLength={100} /></label>
      <label className="text-sm font-semibold">What work do you need?<textarea className={field} name="description" required maxLength={2500} rows={5} /></label>
      <div className="grid gap-4 sm:grid-cols-2">
        <label className="text-sm font-semibold">District<select className={field} name="district" defaultValue="" required>
          <option value="" disabled>Choose district</option>{districts.map(district => <option key={district}>{district}</option>)}
        </select></label>
        <label className="text-sm font-semibold">Budget in LSL (optional)<input className={field} name="budget" type="number" min="1" max="100000000" step="0.01" /></label>
      </div>
      <label className="text-sm font-semibold">Reply deadline (local time)<input className={field} name="deadline" type="datetime-local" required /></label>
      <Feedback text={error} error />
      <button className={action} disabled={busy}>{busy ? 'Sending…' : 'Send request'}</button>
    </form>
  </div>
}

export function DirectRequests() {
  const requests = useAccountResource<Request[]>(endpoint + '/mine')
  return <>
    <WorkspaceTitle title="Direct requests" intro="View requests you sent and private enquiries for your provider profile." />
    <Feedback text={requests.error || (requests.loading ? 'Loading requests…' : '')} error={!!requests.error} />
    {requests.data && <div className="grid gap-4 lg:grid-cols-2">
      {([true, false] as const).map(sent => {
        const rows = requests.data!.filter(item => item.sent === sent)
        return <section className={panel} key={String(sent)}>
          <h2 className="text-xl font-semibold text-[#163e35]">{sent ? 'Sent' : 'Received'}</h2>
          {rows.length === 0 && <p className="mt-3 text-sm">No requests yet.</p>}
          <ul className="mt-2 divide-y divide-slate-200">{rows.map(item => <li key={item.id} className="py-2">
            <Link className="inline-flex min-h-11 items-center font-semibold text-[#163e35] underline" href={`${path}/${item.id}`}>{item.title}</Link>
            <p className="pb-2 text-sm">{sent ? item.providerName : 'Konaki customer'} · {labels[item.requestType]} · {item.status}</p>
          </li>)}</ul>
        </section>
      })}
    </div>}
  </>
}

export function DirectRequestDetail({ id }: { id: string }) {
  const request = useAccountResource<Request>(`${endpoint}/${id}`)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const item = request.data

  async function end(transition: 'cancel' | 'decline') {
    setBusy(true)
    setError('')
    try {
      const result = await sessionRequest(`${endpoint}/${id}/${transition}`, 'POST')
      if (result.ok) request.reload()
      else setError(await responseMessage(result))
    } catch {
      setError('Konaki could not update this request. Try again.')
    } finally {
      setBusy(false)
    }
  }

  return <div className="space-y-4">
    <Link className={quiet} href={path}>Back to direct requests</Link>
    <Feedback text={error || request.error || (request.loading ? 'Loading request…' : '')} error={!!(error || request.error)} />
    {item && <>
      <section className={panel}>
        <WorkspaceTitle title={item.title} intro={`${item.sent ? item.providerName : 'Konaki customer'} · ${labels[item.requestType]} · ${item.status}`} />
        {item.listingTitle && <p className="mb-2 text-sm font-semibold">{item.listingTitle}</p>}
        <p className="whitespace-pre-wrap break-words">{item.description}</p>
        <p className="my-3 text-sm">{item.district} · {item.budget === null ? 'Open budget' : `Budget M${item.budget.toFixed(2)}`}</p>
        <p className="my-3 text-sm">Reply by {new Date(item.deadline).toLocaleString('en-LS')}</p>
        <div className="flex flex-wrap gap-2">
          {item.businessPhone && <a className={action} href={`tel:${item.businessPhone}`}>Call {item.businessPhone}</a>}
          {item.sent && item.providerSlug && <Link className={quiet} href={`/marketplace/providers/${item.providerSlug}`}>View provider profile</Link>}
          {item.status === 'Open' && <button type="button" className={quiet} disabled={busy}
            onClick={() => void end(item.sent ? 'cancel' : 'decline')}>{item.sent ? 'Cancel request' : 'Decline request'}</button>}
        </div>
      </section>
      {item.quote && <section className={panel}>
        <h2 className="text-xl font-semibold text-[#163e35]">Quotation · M{item.quote.amount.toFixed(2)}</h2>
        <p className="mt-2 whitespace-pre-wrap break-words">{item.quote.description}</p>
        <Link className={quiet} href={`/marketplace/quotations/${item.quote.id}`}>Review quotation</Link>
      </section>}
      {!item.quote && !item.sent && item.status === 'Open' &&
        <QuotationForm jobId={id} signedIn direct onSubmitted={request.reload} />}
    </>}
  </div>
}
