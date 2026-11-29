'use client'

import Link from 'next/link'
import { useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { QuoteItems, readItems, type QuoteItem } from './quote-items'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'

type Terms = { items: QuoteItem[] | null; amount: number; description: string; validUntil: string; version: number; changeRequest: string | null }
type Details = {
  quote: Terms & { provider: string; status: string; customer: boolean; open: boolean; canRevise: boolean }
  history: Terms[]
}

function QuotedTerms({ terms }: { terms: Terms }) {
  return <>
    <p className="font-semibold">M{terms.amount.toFixed(2)}</p>
    <p className="my-2 whitespace-pre-wrap break-words">{terms.description}</p>
    <ul className="mb-2 text-sm">{terms.items?.map((item, index) => <li key={index}>{item.label} · M{item.amount.toFixed(2)}</li>)}</ul>
    <p className="text-sm">Valid until {new Date(terms.validUntil).toLocaleString('en-LS')}</p>
  </>
}

export function QuotationDetail({ id }: { id: string }) {
  const endpoint = `/api/marketplace/quotations/${encodeURIComponent(id)}`
  const resource = useAccountResource<Details>(endpoint)
  const quote = resource.data?.quote
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [status, setStatus] = useState('')

  async function update(transition: string, payload?: Record<string, unknown>) {
    if (!quote) return
    setBusy(true)
    setError('')
    setStatus('')
    try {
      const response = await sessionRequest(`${endpoint}/${transition}`, 'POST', { version: quote.version, ...payload })
      if (response.ok) {
        setStatus('Quotation updated.')
        resource.reload()
      } else setError(await responseMessage(response))
    } catch {
      setError('Konaki could not update the quotation. Try again.')
    } finally {
      setBusy(false)
    }
  }

  function submit(event: FormEvent<HTMLFormElement>, transition: 'request-changes' | 'revise') {
    event.preventDefault()
    const values = new FormData(event.currentTarget)
    if (transition === 'request-changes') {
      void update(transition, { note: values.get('note') })
      return
    }
    const validity = String(values.get('validity') ?? '')
    void update(transition, { terms: {
      amount: Number(values.get('amount')), description: values.get('description'), items: readItems(values),
      validUntil: validity ? new Date(validity).toISOString() : null,
    } })
  }

  const actionable = quote?.open && ['Submitted', 'Revised', 'ChangesRequested', 'Expired'].includes(quote.status)
  const validity = quote ? new Date(quote.validUntil) : null
  const localValidity = validity && validity > new Date()
    ? new Date(validity.getTime() - validity.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
    : ''
  const reviewable = quote && ['Submitted', 'Revised'].includes(quote.status)
  return <div className="space-y-4">
    <WorkspaceTitle title="Quotation" intro={quote ? `${quote.provider} · Version ${quote.version} · ${quote.status}` : undefined} />
    <Feedback text={error || resource.error || (resource.loading ? 'Loading quotation…' : status)} error={!!(error || resource.error)} />
    {quote && <>
      <section className={panel}>
        <QuotedTerms terms={quote} />
        {quote.changeRequest && <p className="mt-3 whitespace-pre-wrap break-words"><strong>Customer requested changes.</strong> {quote.changeRequest}</p>}
        {quote.status === 'Accepted' && <p className="mt-3 text-sm">The parties agreed to this version. <Link className="underline" href="/marketplace/bookings">Open bookings</Link></p>}
        {actionable && <div className="mt-4 flex flex-wrap gap-2">
          {quote.customer && reviewable && <button className={action} disabled={busy} onClick={() => {
            if (window.confirm('Accept this version and agree to its scope and price? This closes bidding for the job.')) void update('accept')
          }}>Accept quotation</button>}
          <button className={quiet} disabled={busy} onClick={() => void update(quote.customer ? 'decline' : 'withdraw')}>
            {quote.customer ? 'Decline quotation' : 'Withdraw quotation'}
          </button>
        </div>}
      </section>
      {actionable && quote.canRevise && (quote.customer ? reviewable &&
        <form method="post" className={panel} onSubmit={event => submit(event, 'request-changes')}>
          <label className="block font-semibold">Request changes<textarea className={field} name="note" rows={3} required maxLength={500} /></label>
          <button className={action} disabled={busy}>Send request</button>
        </form> :
        <form key={quote.version} method="post" className={`${panel} grid gap-3`} onSubmit={event => submit(event, 'revise')}>
          <h2 className="text-xl font-semibold text-[#163e35]">Revise quotation</h2>
          <label className="font-semibold">Total in LSL<input className={field} name="amount" type="number" min="1" max="100000000" step="0.01" required defaultValue={quote.amount} /></label>
          <label className="font-semibold">Work included<textarea className={field} name="description" required maxLength={1500} rows={4} defaultValue={quote.description} /></label>
          <label className="font-semibold">Valid until (optional)<input className={field} name="validity" type="datetime-local" defaultValue={localValidity} /></label>
          <QuoteItems initial={quote.items ?? []} />
          <button className={action} disabled={busy}>Submit revision</button>
        </form>)}
      {!!resource.data?.history.length && <section className={panel}>
        <h2 className="text-xl font-semibold text-[#163e35]">Previous versions</h2>
        {resource.data.history.map(version => <details className="mt-3" key={version.version}>
          <summary className="cursor-pointer font-semibold">Version {version.version}</summary>
          <QuotedTerms terms={version} />
          {version.changeRequest && <p className="mt-2 whitespace-pre-wrap break-words">Requested change · {version.changeRequest}</p>}
        </details>)}
      </section>}
    </>}
  </div>
}
