'use client'

import { useState, type FormEvent } from 'react'
import { action, Feedback, field, panel, quiet } from '@/modules/identity/components/workspace-shell'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { sessionRequest } from '@/modules/identity/services/account-client'

const base = '/api/admin/providers'
type Summary = { id: string; name: string; district: string; status: string; businessPhone?: string; businessEmail?: string }
type Term = { isTrial: boolean; id: string; plan: string; startsAt: string; endsAt: string; complimentary: boolean; categories: string[]; cancelledAt: string | null; grantedBy: string | null; revokedBy: string | null }
type Details = {
  profile: Summary & { type: string; slug: string; headline: string; description: string; serviceAreas: string[]; category: string; trialEndsAt: string; isVerified: boolean }
  account: { firstName: string; lastName: string; email: string; status: string } | null
  active: Term | null; terms: Term[]
  invoices: { id: string; planName: string; amount: number; currency: string; status: string; method: string; createdAt: string }[]
  listings: { id: string; title: string; kind: string; status: string; category: string; description: string }[]
  photos: { id: string; purpose: string; status: string }[]
  verification: { kind: string; status: string; reason?: string; submittedAt: string }[]
  analytics: { profileVisits: number; viewingNow: number } | null
}

const date = (value: string) => new Date(value).toLocaleDateString('en-LS', { timeZone: 'Africa/Maseru' })

export function ProviderDirectoryAdmin() {
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [selected, setSelected] = useState<string>()
  const directory = useAccountResource<{ total: number; items: Summary[] }>(`${base}?page=${page}&search=${encodeURIComponent(search)}`)
  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSearch(String(new FormData(event.currentTarget).get('search')).trim())
    setPage(1)
  }
  return <section className={`mt-6 ${panel} space-y-4`}>
    <h2 className="text-2xl font-semibold text-[#163e35]">All providers</h2>
    <form onSubmit={filter} className="flex flex-wrap items-end gap-2">
      <label className="text-sm font-semibold">Name or business email<input className={field} name="search" maxLength={200} /></label>
      <button className={quiet}>Search</button>
    </form>
    <Feedback text={directory.error || (directory.loading ? 'Loading providers…' : '')} error={!!directory.error} />
    <ul className="divide-y divide-slate-200">{directory.data?.items.map(row => <li className="py-3" key={row.id}>
      <button type="button" className={quiet} aria-expanded={selected === row.id}
        onClick={() => setSelected(current => current === row.id ? undefined : row.id)}>{row.name}</button>
      <span className="ml-2 text-sm">{row.district} · {row.status}</span>
      {selected === row.id && <ProviderDetails id={row.id} />}
    </li>)}</ul>
    {directory.data?.total === 0 && <p>No matching providers.</p>}
    <div className="flex gap-2">
      {page > 1 && <button className={quiet} onClick={() => setPage(page - 1)}>Previous</button>}
      {directory.data && page * 20 < directory.data.total && <button className={quiet} onClick={() => setPage(page + 1)}>Next</button>}
    </div>
  </section>
}

function ProviderDetails({ id }: { id: string }) {
  const path = `${base}/${id}`
  const resource = useAccountResource<Details>(path)
  const data = resource.data
  const [status, setStatus] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function update(route: string, message: string, body?: object) {
    setBusy(true)
    setError('')
    setStatus('')
    try {
      const result = await sessionRequest(path + route, 'POST', body)
      if (!result.ok) setError(await responseMessage(result))
      else { setStatus(message); resource.reload() }
    } catch { setError('Unable to update this subscription. Try again.') }
    finally { setBusy(false) }
  }

  return <div className="mt-3 space-y-4 rounded-lg bg-slate-50 p-4">
    <Feedback text={error || resource.error || (resource.loading ? 'Loading provider details…' : status)} error={!!(error || resource.error)} />
    {data && <>
      <div>
        <h3 className="font-semibold">{data.profile.name} · {data.profile.type}</h3>
        <p>{data.profile.headline}</p>
        <p className="whitespace-pre-wrap break-words">{data.profile.description}</p>
        <p className="mt-2 text-sm">Based in {data.profile.district} · Coverage {[data.profile.district, ...data.profile.serviceAreas].join(', ')} · {data.profile.category}</p>
        <p className="text-sm">{data.profile.isVerified ? 'Verified provider' : 'Verification badge inactive'} · {data.analytics?.profileVisits ?? 0} profile visits · {data.analytics?.viewingNow ?? 0} viewing now</p>
        <div className="mt-2 flex flex-wrap gap-2">
          {data.profile.businessPhone && <a className={quiet} href={`tel:${data.profile.businessPhone}`}>Call {data.profile.businessPhone}</a>}
          {data.profile.businessEmail && <a className={quiet} href={`mailto:${encodeURIComponent(data.profile.businessEmail)}`}>{data.profile.businessEmail}</a>}
        </div>
        {data.account && <p className="mt-2 break-all text-sm">Account · {data.account.firstName} {data.account.lastName} · {data.account.email} · {data.account.status}</p>}
      </div>
      <div>
        <h3 className="font-semibold">Current subscription</h3>
        <p className="text-sm">{data.active ? `${data.active.plan} · ${data.active.complimentary ? 'Complimentary' : 'Paid'} · ends ${date(data.active.endsAt)}`
          : `No active term · Trial date ${date(data.profile.trialEndsAt)}`}</p>
        {data.active?.complimentary && !data.active.isTrial && <button className={quiet} disabled={busy} onClick={() => {
          if (window.confirm('Revoke this complimentary plan immediately?')) void update(`/complimentary/${data.active!.id}/revoke`, 'Complimentary access revoked.')
        }}>Revoke complimentary access</button>}
        {!data.active && <form className="mt-3 flex flex-wrap items-end gap-2" onSubmit={event => {
          event.preventDefault()
          const values = new FormData(event.currentTarget)
          void update('/complimentary', 'Complimentary access granted.', { plan: values.get('plan'), days: Number(values.get('days')) })
        }}>
          <label className="text-sm">Plan<select className={field} name="plan"><option value="Basic">Starter</option><option>Pro</option></select></label>
          <label className="text-sm">Days<input className={field} type="number" name="days" min="1" max="3650" defaultValue="30" required /></label>
          <button className={action} disabled={busy}>Grant free access</button>
        </form>}
      </div>
      <details open><summary className="cursor-pointer font-semibold">Subscription history ({data.terms.length})</summary>
        <ul className="space-y-2 text-sm">{data.terms.map(term => <li key={term.id}>
          {term.plan} · {term.complimentary ? 'Complimentary' : 'Paid'} · {date(term.startsAt)} to {date(term.endsAt)}
          {term.revokedBy ? ' · Revoked' : term.cancelledAt ? ' · Cancelled' : ''}
          {term.categories.length > 0 && ` · ${term.categories.join(', ')}`}
        </li>)}</ul>
      </details>
      <details><summary className="cursor-pointer font-semibold">Checkout history ({data.invoices.length})</summary>
        <ul className="text-sm">{data.invoices.map(row => <li key={row.id}>{row.planName} · {row.currency} {row.amount} · {row.method} · {row.status} · {date(row.createdAt)}</li>)}</ul>
      </details>
      <details><summary className="cursor-pointer font-semibold">Listings and portfolio ({data.listings.length})</summary>
        {data.listings.map(row => <p key={row.id} className="text-sm">{row.title} · {row.kind} · {row.status} · {row.category} · {row.description}</p>)}
      </details>
      <details><summary className="cursor-pointer font-semibold">Photos ({data.photos.length})</summary>
        {data.photos.map(row => <p key={row.id} className="text-sm">{row.purpose} · {row.status}</p>)}
      </details>
      <details><summary className="cursor-pointer font-semibold">Verification history ({data.verification.length})</summary>
        {data.verification.map((row, index) => <p key={index} className="text-sm">{row.kind} · {row.status} · {date(row.submittedAt)} {row.reason}</p>)}
      </details>
    </>}
  </div>
}
