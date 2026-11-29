'use client'

import Link from 'next/link'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'
import { categories } from '../data/demo-providers'

type Term = { isTrial: boolean; complimentary: boolean; id: string; plan: string; startsAt: string; endsAt: string; cancelledAt?: string; categoryLimit: number | null; categories: string[] }
type Invoice = { id: string; plan: string; planName: string; amount: number; currency: string; method: string; status: string; operation: string; confirmAt?: string; expiresAt: string }
type Billing = { trialDaysRemaining: number | null; plan: Plan; trialEligible: boolean; usage: { bids: number; direct: number; photos: number; listings: number; resetAt: string }; trialEndsAt: string | null; primaryCategory: string; active: Term | null; graceEndsAt: string | null; terms: Term[]; invoices: Invoice[] }
export type Plan = { listingLimit: number | null; portfolioLimit: number; directQuoteLimit: number | null; bidLimit: number | null; contactReveal: boolean; matchingEmail: boolean; code: string; name: string; monthlyPrice: number; categoryLimit: number | null; extraCategories: number }
const date = (value: string) => new Intl.DateTimeFormat('en-LS', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Maseru' }).format(new Date(value))
const money = (value: number) => `M${value.toFixed(2)}`

export function BillingWorkspace({ initialPlan = 'Basic' }: { initialPlan?: string }) {
  const provider = useAccountResource<{ id: string } | null>('/api/marketplace/providers/mine')
  return <>
    <WorkspaceTitle title="Marketplace subscriptions" intro="Manage your plan, usage and simulated payments." />
    <Feedback text={provider.error || (provider.loading ? 'Loading your provider profile…' : '')} error={!!provider.error} />
    {provider.data && <ProviderBilling providerId={provider.data.id} initialPlan={initialPlan} />}
    {provider.data === null && <Link className={action} href="/marketplace/provider">Create your provider profile</Link>}
  </>
}

function ProviderBilling({ providerId, initialPlan }: { providerId: string; initialPlan: string }) {
  const prefix = '/api/marketplace/billing'
  const base = `${prefix}/providers/${providerId}`
  const catalogue = useAccountResource<{ simulationEnabled: boolean; plans: Plan[] }>(prefix + '/plans')
  const billing = useAccountResource<Billing>(base)
  const [requestedPlan, setPlan] = useState(initialPlan)
  const [method, setMethod] = useState('BankCard')
  const [scenario, setScenario] = useState('success')
  const [busy, setBusy] = useState(false)
  const [feedback, setFeedback] = useState('')
  const attempt = useRef<{ signature: string; key: string } | undefined>(undefined)
  const pending = billing.data?.invoices.find(item => item.status === 'Pending')
  const current = billing.data?.active
  const availablePlans = catalogue.data?.plans.filter(item => item.monthlyPrice > 0)
  const selected = availablePlans?.find(item => item.code === requestedPlan) ?? availablePlans?.[0]
  const plan = selected?.code
  const { reload } = billing
  useEffect(() => {
    if (!pending?.id) return
    const interval = window.setInterval(reload, 5000)
    return () => window.clearInterval(interval)
  }, [pending?.id, reload])

  async function request(path: string, verb: string, body?: unknown) {
    setBusy(true); setFeedback('')
    try {
      const response = await sessionRequest(path, verb, body)
      if (!response.ok) { setFeedback(await responseMessage(response)); return false }
      reload()
      return true
    } catch { setFeedback('The request did not complete. Try again to check its result.'); return false }
    finally { setBusy(false) }
  }

  async function begin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!plan) return
    const signature = `${plan}:${method}`
    if (attempt.current?.signature !== signature) {
      const bytes = crypto.getRandomValues(new Uint8Array(16))
      bytes[6] = (bytes[6] & 15) | 64
      bytes[8] = (bytes[8] & 63) | 128
      const hex = Array.from(bytes, value => value.toString(16).padStart(2, '0')).join('')
      attempt.current = { signature, key: `${hex.slice(0,8)}-${hex.slice(8,12)}-${hex.slice(12,16)}-${hex.slice(16,20)}-${hex.slice(20)}` }
    }
    if (await request(base + '/checkout', 'POST', { plan, method, key: attempt.current.key })) attempt.current = undefined
  }

  const operation = current?.isTrial ? 'The paid term starts immediately after successful payment and replaces the trial.'
    : !current ? 'Starts a one-month term after confirmation.'
    : current.plan === plan ? 'Renews for one month after the current term.'
    : plan === 'Pro' ? 'Starts Pro immediately at the full monthly price, with no credit for the remaining Starter term.'
    : 'Starts Starter after the current Pro term ends.'
  return <>
    <Feedback text={feedback || catalogue.error || billing.error || (billing.loading ? 'Loading billing history…' : '')} error={!!(feedback || catalogue.error || billing.error)} />
    {catalogue.data?.simulationEnabled && <p role="status" className="mb-4 rounded-lg border border-amber-300 bg-amber-50 p-3 font-semibold text-amber-950">Test mode · Simulated payments only. No money is collected.</p>}
    <div className="grid gap-4 lg:grid-cols-2">
      <section className={panel}>
        <h2 className="text-xl font-semibold text-[#163e35]">Current plan</h2>
        {current ? <>
          <p className="mt-2 font-semibold">{current.plan === 'Basic' ? 'Starter' : current.plan}{current.isTrial ? ' · Trial' : current.complimentary ? ' · Complimentary' : ''} · ends {date(current.endsAt)}</p>
          <p className="mt-1 text-sm">{current.categoryLimit === null ? 'All catalogue categories available for selection' : `${current.categoryLimit} categories including your primary category`}</p>
          <p className="my-2 text-sm">{current.cancelledAt ? 'Cancelled at term end. Existing paid access remains active.' : 'Renewal requires a new checkout.'}</p>
          {!current.cancelledAt && !current.complimentary && <button className={quiet} disabled={busy} type="button"
            onClick={() => { if (window.confirm('Cancel after the current paid term?')) void request(base + '/cancel', 'POST') }}>Cancel at term end</button>}
        </> : <p className="mt-2 text-sm">Free Forever · M0/month</p>}
        {!current && billing.data && <button className={quiet} disabled={busy}
          onClick={() => void request(base + '/free', 'POST')}>Use Free Forever</button>}
        {billing.data?.trialDaysRemaining != null && <p className="mt-2 text-sm">{billing.data.trialDaysRemaining} trial days remaining.</p>}
        {billing.data?.trialEligible && <button className={action} disabled={busy}
          onClick={() => void request(base + '/trial', 'POST')}>Activate 14-day Pro trial</button>}
        {billing.data && <div className="mt-4">
          <h3 className="font-semibold">Your usage</h3>
          <dl className="text-sm">{([
            ['Service categories', 1 + (current?.categories.length ?? 0), current ? current.categoryLimit : billing.data.plan.categoryLimit],
            ['Published listings', billing.data.usage.listings, billing.data.plan.listingLimit],
            ['Portfolio photos', billing.data.usage.photos, billing.data.plan.portfolioLimit],
            ['Direct quotes this period', billing.data.usage.direct, billing.data.plan.directQuoteLimit],
            ['Competitive bids this period', billing.data.usage.bids, billing.data.plan.bidLimit],
          ] as const).map(([label, used, limit]) => <div key={label} className="mt-2">
            <dt>{label}</dt><dd>{used} / {limit ?? 'Unlimited'}</dd>
            {limit !== null && limit > 0 && <progress aria-label={label} value={Math.min(used, limit)} max={limit} />}
          </div>)}</dl>
          <p className="mt-2 text-sm">Monthly allowances reset {date(billing.data.usage.resetAt)}.</p>
        </div>}
      </section>
      <section className={panel}>
        <h2 className="text-xl font-semibold text-[#163e35]">Checkout</h2>
        {current?.complimentary && !current.isTrial ? <p className="mt-2 text-sm">Your complimentary plan is active. Checkout is available after it ends.</p>
          : catalogue.data && !catalogue.data.simulationEnabled ? <p className="mt-2 text-sm">Simulated checkout is disabled.</p>
          : !current && !billing.data ? <p className="mt-2 text-sm">Loading checkout…</p>
          : pending ? <form className="mt-3 grid gap-3" method="post" onSubmit={event => {
            event.preventDefault()
            if (scenario !== 'pending' && scenario !== 'delayed') attempt.current = undefined
            void request(`${prefix}/checkout/${pending.id}/simulate`, 'POST', { scenario })
          }}>
            <p className="text-sm">{pending.planName} · {money(pending.amount)} · {pending.confirmAt ? 'Delayed confirmation scheduled' : 'Awaiting test confirmation'}</p>
            <label className="text-sm font-semibold">Simulate outcome<select className={field} value={scenario} onChange={event => setScenario(event.target.value)}>
              <option value="success">Successful payment</option><option value="failure">Failed payment</option><option value="pending">Keep pending</option><option value="cancel">Cancelled payment</option><option value="delayed">Delayed confirmation</option><option value="expire">Expired payment</option>
            </select></label>
            <button className={action} disabled={busy}>Apply test outcome</button>
          </form> : <form className="mt-3 grid gap-3" method="post" onSubmit={begin}>
            <label className="text-sm font-semibold">Plan<select className={field} value={plan ?? ''} onChange={event => setPlan(event.target.value)}>
              {availablePlans?.map(item => <option key={item.code} value={item.code}>{item.name} · {money(item.monthlyPrice)}</option>)}
            </select></label>
            <label className="text-sm font-semibold">Test payment method<select className={field} value={method} onChange={event => setMethod(event.target.value)}>
              <option value="BankCard">Demo bank card</option><option value="MPesa">Demo M-Pesa</option><option value="EcoCash">Demo EcoCash</option>
            </select></label>
            <p className="text-sm">{operation}</p>
            <button className={action} disabled={busy || !selected}>Start test checkout {selected && `· ${money(selected.monthlyPrice)}`}</button>
          </form>}
      </section>
    </div>
    {current && billing.data && <form key={current.id + current.categories.join(',')} method="post" className={`mt-4 ${panel}`}
      onSubmit={event => {
        event.preventDefault()
        const selected = new FormData(event.currentTarget).getAll('categories')
        void request(base + '/categories', 'PUT', { categories: selected })
      }}>
      <h2 className="text-xl font-semibold text-[#163e35]">Listing categories</h2>
      <p className="my-2 text-sm">Your primary category is always included in the paid allowance.</p>
      <div className="grid sm:grid-cols-2 lg:grid-cols-3">{categories.map(([key,label]) => <label key={key} className="flex min-h-11 items-center gap-2 text-sm">
        <input type="checkbox" name="categories" value={key} disabled={key === billing.data?.primaryCategory}
          defaultChecked={key === billing.data?.primaryCategory || current.categories.includes(key)} /> {label}</label>)}</div>
      <button className={`mt-3 ${action}`} disabled={busy}>Save categories</button>
    </form>}
    {!!billing.data?.terms.length && <section className={`mt-4 ${panel}`}><h2 className="text-xl font-semibold text-[#163e35]">Subscription history</h2>
      <ul className="mt-3 space-y-2 text-sm">{billing.data.terms.map(term => <li key={term.id}>{term.plan === 'Basic' ? 'Starter' : term.plan} · {date(term.startsAt)} to {date(term.endsAt)}</li>)}</ul></section>}
    {!!billing.data?.invoices.length && <section className={`mt-4 ${panel}`}><h2 className="text-xl font-semibold text-[#163e35]">Invoices and test receipts</h2>
      <ul className="mt-3 space-y-3">{billing.data.invoices.map(item => <li key={item.id} className="rounded-lg border p-3 text-sm">
        <p className="font-semibold">{item.planName} · {money(item.amount)} · {item.status}</p>
        <details className="mt-1"><summary className="min-h-11 cursor-pointer py-2 underline">{item.status === 'Succeeded' ? 'View test receipt' : 'View invoice details'}</summary>
          <p className="break-all">Reference {item.id}</p><p>{item.operation} · {item.method} · {item.currency}</p>
        </details>
      </li>)}</ul></section>}
  </>
}
