'use client'

import { useState, type FormEvent } from 'react'
import Link from 'next/link'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { QuoteItems, readItems } from './quote-items'
import { action, Feedback, field, panel } from '@/modules/identity/components/workspace-shell'

export function QuotationForm({ jobId, signedIn, direct = false, onSubmitted }: { jobId: string; signedIn: boolean; direct?: boolean; onSubmitted?: () => void }) {
  const [feedback, setFeedback] = useState('')
  const [busy, setBusy] = useState(false)
  const [sent, setSent] = useState(false)

  const provider = useAccountResource<{ id: string } | null>(signedIn && !direct ? '/api/marketplace/providers/mine' : null)
  const allowances = useAccountResource<{
    plan: { bidLimit: number | null }
    usage: { bids: number; resetAt: string }
  }>(provider.data ? `/api/marketplace/billing/providers/${provider.data.id}` : null)
  const limit = allowances.data?.plan.bidLimit
  const used = allowances.data?.usage.bids ?? 0

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const validity = String(data.get('validity') ?? '')
    setBusy(true)
    setFeedback('')
    try {
      const response = await sessionRequest(`/api/marketplace/${direct ? 'service-requests' : 'jobs'}/${jobId}/quotations`, 'POST', {
        amount: Number(data.get('amount')), items: readItems(data), description: data.get('description'), validUntil: validity ? new Date(validity).toISOString() : null,
      })
      if (response.ok) {
        setSent(true)
        onSubmitted?.()
      }
      else setFeedback(response.status === 403 ? 'Publish a provider profile before submitting a quotation.' : await responseMessage(response))
    } catch { setFeedback('The marketplace could not submit your quotation. Try again.') }
    finally { setBusy(false) }
  }

  if (!signedIn) return <Link className={action} href={`/login?returnTo=${encodeURIComponent(`/marketplace/jobs/${jobId}`)}`}>Sign in to quote</Link>
  if (sent) return <p role="status" className={panel}>Quotation submitted. The customer can review it and call your published business number.</p>
  if (!direct && (provider.loading || allowances.loading)) return <p role="status">Checking bidding access…</p>
  if (!direct && provider.data === null) return <Link className={action} href="/marketplace/provider">Set up a provider profile to bid</Link>
  if (!direct && limit === 0) return <section className={panel}>
    <h2 className="font-semibold">Unlock competitive bidding</h2>
    <p className="my-2 text-sm">Upgrade to Starter to submit quotations for jobs that match your services.</p>
    <Link className={action} href="/pricing">Compare Starter and Pro</Link>
  </section>
  if (!direct && typeof limit === 'number' && used >= limit) return <section className={panel}>
    <p>You have used all {limit} bids for this period. Your allowance resets {new Date(allowances.data!.usage.resetAt).toLocaleDateString('en-LS')}.</p>
    <Link className={action} href="/pricing">Explore unlimited Pro bidding</Link>
  </section>
  return <form method="post" onSubmit={submit} className={`${panel} grid gap-4`}>
    <h2 className="text-xl font-semibold text-[#163e35]">Submit a quotation</h2>
    <label className="text-sm font-semibold">Total in LSL<input className={field} name="amount" type="number" min="1" max="100000000" step="0.01" required /></label>
    <label className="text-sm font-semibold">Work included<textarea className={field} name="description" maxLength={1500} required rows={4} /></label>
    <label className="text-sm font-semibold">Valid until (optional)<input className={field} name="validity" type="datetime-local" /></label>
    <QuoteItems />
    <Feedback text={feedback} error /><button disabled={busy} className={action}>{busy ? 'Submitting…' : 'Submit quotation'}</button>
  </form>
}
