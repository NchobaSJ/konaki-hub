'use client'

import Link from 'next/link'
import { useEffect, useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, useWorkspaceProfile, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'
import { ProviderDirectoryAdmin } from './provider-directory-admin'
import { ProfileShare } from './profile-share'
import { ContactFields, JobContactPreferences, readJobContact } from './job-contact-preferences'
import { ProviderOfferings } from './provider-offerings'
import { ProviderVerification } from './provider-verification'
import { MarketplacePhotos } from './marketplace-photos'
import { categories, districts } from '../data/demo-providers'

type Provider = {
  id: string; slug: string; type: string; name: string; headline: string; description: string;
  district: string; category: string; serviceAreas: string[]; businessPhone: string | null; businessEmail: string | null; publishPhone: boolean; supportsWhatsApp: boolean; facebookUrl: string | null; status: string;
}
type Analytics = { last30Days: number; profileVisits: number; viewingNow: number }
type Job = { id: string; title: string; description: string; district: string; category: string; budget: number | null; status: string; deadline: string }
type Quote = { id: string; providerName: string; providerSlug: string | null; businessPhone: string | null; amount: number; description: string; status: string; isVerified: boolean; createdAt: string; validUntil: string }

function useAction() {
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  async function run(path: string, method = 'POST', data?: unknown) {
    setBusy(true)
    setMessage('')
    try {
      const response = await sessionRequest('/api/marketplace/' + path, method, data)
      if (response.ok) return true
      setMessage(await responseMessage(response))
    } catch { setMessage('The marketplace is temporarily unavailable. Please try again.') }
    finally { setBusy(false) }
    return false
  }
  return { run, busy, message }
}

function DistrictCategory({ district, category, provider, allowed }: { district?: string; category?: string; provider?: boolean; allowed?: string[] }) {
  return <div className="grid gap-3 sm:grid-cols-2">
    <label className="text-sm font-semibold">{provider ? 'Based in (primary district)' : 'District'}<select className={field} name="district" required defaultValue={district ?? ''}>
      <option value="">Select a district</option>{districts.map(name => <option key={name}>{name}</option>)}</select></label>
    <label className="text-sm font-semibold">{provider ? 'Primary service category' : 'Category'}<select className={field} name="category" required defaultValue={category ?? ''}>
      <option value="">Select a category</option>{categories.filter(([key]) => !allowed || allowed.includes(key)).map(([key, title]) => <option key={key} value={key}>{title}</option>)}</select></label>
  </div>
}

function ProviderEditor({ provider, saved }: { provider?: Provider; saved: () => void }) {
  const submit = useAction()
  const published = provider?.status === 'Published'
  const billing = useAccountResource<{ plan: { code: string }; active: { categories: string[] } | null; graceCategories: string[] }>(
    provider ? `/api/marketplace/billing/providers/${provider.id}` : null)
  const allowed = provider && billing.data?.plan.code !== 'Free' ? [provider.category, ...(billing.data?.active?.categories ?? billing.data?.graceCategories ?? [])] : undefined
  async function handle(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const values = {
      type: published ? provider.type : data.get('type'), name: data.get('name'), headline: data.get('headline'), description: data.get('description'),
      district: data.get('district'), category: data.get('category'), serviceAreas: data.getAll('serviceAreas'),
      businessPhone: String(data.get('businessPhone')).trim(), businessEmail: String(data.get('businessEmail')).trim(),
      publishPhone: data.has('publishPhone'), supportsWhatsApp: data.has('supportsWhatsApp'), facebookUrl: String(data.get('facebookUrl')).trim(),
    }
    if (await submit.run(provider ? `providers/${provider.id}` : 'providers', provider ? 'PATCH' : 'POST', values)) saved()
  }
  return <form id="provider-editor" method="post" onSubmit={handle} className={`${panel} grid max-w-3xl gap-4`}>
    <h2 className="text-xl font-semibold text-[#163e35]">{provider ? 'Edit profile' : 'Create a provider profile'}</h2>
    <label className="text-sm font-semibold">Profile type<select className={field} name="type" disabled={published} defaultValue={provider?.type ?? 'Individual'}>
      <option value="Individual">Individual professional</option><option value="Business">Business provider</option></select></label>
    <label className="text-sm font-semibold">Display name<input className={field} name="name" readOnly={published} required maxLength={100} defaultValue={provider?.name} /></label>
    <label className="text-sm font-semibold">Professional headline<input className={field} name="headline" readOnly={published} required maxLength={120} defaultValue={provider?.headline} /></label>
    <label className="text-sm font-semibold">About<textarea className={field} name="description" readOnly={published} required maxLength={2000} rows={4} defaultValue={provider?.description} /></label>
    <DistrictCategory district={provider?.district} category={provider?.category} provider allowed={allowed} />
    <fieldset><legend className="text-sm font-semibold">Additional service districts</legend>
      <div className="grid grid-cols-2 gap-2 pt-2 sm:grid-cols-3">{districts.map(name => <label className="flex min-h-11 items-center gap-2 text-sm" key={name}>
        <input name="serviceAreas" type="checkbox" value={name} defaultChecked={provider?.serviceAreas.includes(name)} />{name}</label>)}</div>
    </fieldset>
    <label className="text-sm font-semibold">Business phone<input className={field} name="businessPhone" type="tel"
      required pattern="\+[1-9][0-9]{6,14}" placeholder="+266…" defaultValue={provider?.businessPhone ?? ''} /></label>
    <label className="flex min-h-11 items-center gap-2 text-sm font-semibold">
      <input type="checkbox" name="publishPhone" defaultChecked={provider?.publishPhone ?? true} /> Show my business number on the public profile
    </label>
    <label className="flex min-h-11 items-center gap-2 text-sm font-semibold">
      <input type="checkbox" name="supportsWhatsApp" defaultChecked={provider?.supportsWhatsApp} /> This business number supports WhatsApp
    </label>
    <label className="text-sm font-semibold">Facebook page (optional)<input className={field} name="facebookUrl" type="url"
      maxLength={500} placeholder="https://www.facebook.com/yourpage" defaultValue={provider?.facebookUrl ?? ''} /></label>
    <label className="text-sm font-semibold">Business email<input className={field} name="businessEmail" type="email"
      required maxLength={254} defaultValue={provider?.businessEmail ?? ''} /></label>
    <p className="text-sm text-slate-600">Customers can see your business contacts and districts when your profile is published.</p>
    <Feedback text={submit.message} error /><button className={action} disabled={submit.busy}>{published ? 'Save public profile' : 'Save draft'}</button>
  </form>
}

function ProviderStats({ id }: { id: string }) {
  const [stats, setStats] = useState<Analytics | null>()
  const [locked, setLocked] = useState(false)
  useEffect(() => {
    let gone = false
    async function read() {
      if (document.visibilityState !== 'visible') return
      try {
        const response = await sessionRequest(`/api/marketplace/providers/${id}/analytics`)
        const data = response.ok ? await response.json() as Analytics : null
        if (!gone) { setStats(data); setLocked(response.status === 403) }
      } catch { if (!gone) setStats(null) }
    }
    void read()
    const timer = window.setInterval(read, 15000)
    document.addEventListener('visibilitychange', read)
    return () => { gone = true; window.clearInterval(timer); document.removeEventListener('visibilitychange', read) }
  }, [id])
  if (locked) return <p className={panel}>Profile visits and live viewers are included with <Link className="underline" href="/marketplace/billing">Free Forever, Starter and Pro</Link>.</p>
  return <dl className="my-5 grid gap-3 sm:grid-cols-2">
    {([['Profile visits', stats?.profileVisits], ['Views in the last 30 days', stats?.last30Days]] as const).map(([label, value]) =>
      <div key={label} className={panel}><dt className="text-sm text-slate-600">{label}</dt>
        <dd className="mt-1 text-2xl font-bold text-[#163e35]">{value ?? (stats === undefined ? 'Loading…' : 'Unavailable')}</dd></div>)}
  </dl>
}

export function ProviderWorkspace() {
  const { reloadWorkspaces } = useWorkspaceProfile()
  const profile = useAccountResource<Provider | null>('/api/marketplace/providers/mine')
  const change = useAction()
  const quotes = useAccountResource<{ id: string; title: string; amount: number; status: string }[]>(profile.data ? '/api/marketplace/quotations/mine' : null)
  const current = profile.data
  const [editing, setEditing] = useState(false)
  const subscription = useAccountResource<{ plan: { name: string; monthlyPrice: number }; trialEndsAt: string | null;
    active: { endsAt: string; complimentary: boolean } | null }>(current ? `/api/marketplace/billing/providers/${current.id}` : null)
  const opportunities = useAccountResource<Job[]>(current?.status === 'Published' ? '/api/marketplace/jobs/opportunities' : null)
  async function transition(id: string, operation: string) {
    if (await change.run(`providers/${id}/${operation}`)) profile.reload()
  }
  return <>
    <WorkspaceTitle title="Provider profile" intro="Publish your services, manage what contact information customers see, and check profile activity." />
    <Feedback text={profile.loading ? 'Loading profile…' : profile.error} error={!!profile.error} />
    {current && <>
      <section className={panel}>
        <h2 className="text-xl font-semibold text-[#163e35]">{current.name}</h2><p className="mt-1 font-semibold">{current.status === 'Published' ? 'Published · Customers can find your profile' : 'Not published · Hidden from the marketplace'}</p>
        {current.status !== 'Published' && <p className="mt-2 text-sm">{current.status === 'PendingReview'
          ? 'Your profile is waiting for an administrator to review it. It becomes searchable once they approve and publish it.'
          : current.status === 'ChangesRequested'
            ? 'An administrator requested changes. Update your profile and submit it again for approval.'
            : 'Submit your profile for review. An administrator will check it and decide whether to publish it.'}</p>}
        {['Draft', 'ChangesRequested'].includes(current.status) && (!current.businessPhone?.trim() || !current.businessEmail?.trim()) &&
          <p className="mt-2 text-sm">Add your business phone and business email, then save your profile to enable submission.</p>}
        <div className="mt-3 flex flex-wrap gap-2">
          {current.status === 'Published' && <button type="button" className={quiet} onClick={() => setEditing(value => !value)}>{editing ? 'Close editor' : 'Edit public details'}</button>}
          {current.status === 'Published' && <Link className={quiet} href={`/marketplace/providers/${current.slug}`}>View public profile</Link>}
          {['Draft', 'ChangesRequested'].includes(current.status) && (current.businessPhone?.trim() && current.businessEmail?.trim()
            ? <button className={action} disabled={change.busy} onClick={() => transition(current.id, 'submit')}>Submit profile for publication review</button>
            : <a className={action} href="#provider-editor">Complete business contacts</a>)}
          {['Published','PendingReview'].includes(current.status) && <button className={quiet} disabled={change.busy} onClick={() => transition(current.id, 'pause')}>Pause profile</button>}
          <Link className={quiet} href="/marketplace/jobs">Browse job board</Link>
        </div><Feedback text={change.message} error />
      </section>
      {editing && current.status === 'Published' && <ProviderEditor provider={current} saved={() => { setEditing(false); profile.reload() }} />}
      {current.status === 'Published' && <ProfileShare name={current.name} slug={current.slug} />}
      {subscription.data && <section className={`my-4 ${panel}`}>
        <h2 className="font-semibold text-[#163e35]">{subscription.data.plan.name}</h2>
        <p className="my-2 text-sm">{subscription.data.active?.complimentary ? 'Complimentary access' : `M${subscription.data.plan.monthlyPrice}/month`}
          {subscription.data.trialEndsAt ? ` · Trial ends ${new Date(subscription.data.trialEndsAt).toLocaleDateString('en-LS')}` :
            subscription.data.active ? ` · Term ends ${new Date(subscription.data.active.endsAt).toLocaleDateString('en-LS')}` : ''}</p>
        <Link className={quiet} href="/marketplace/billing">Plans and usage</Link>
      </section>}
      <ProviderStats id={current.id} />
      {opportunities.data && <section className={`my-4 ${panel}`}>
        <h2 className="font-semibold text-[#163e35]">Jobs that match your services</h2>
        {opportunities.data.length === 0 ? <p className="mt-2 text-sm">No matching open jobs right now.</p> :
          <ul className="mt-2 space-y-2">{opportunities.data.slice(0, 5).map(job => <li key={job.id}>
            <Link className="font-semibold underline" href={`/marketplace/jobs/${job.id}`}>{job.title}</Link>
            <span className="ml-2 text-sm">{job.district} · {job.budget === null ? 'Open budget' : `M${job.budget}`}</span>
          </li>)}</ul>}
      </section>}
      <MarketplacePhotos providerId={current.id} />
      <ProviderOfferings providerId={current.id} category={current.category} />
      <ProviderVerification providerId={current.id} />
    </>}
    {(!profile.loading && !profile.error && (!current || ['Draft','ChangesRequested'].includes(current.status))) &&
      <ProviderEditor provider={current ?? undefined} saved={async () => {
        if (!current) {
          await sessionRequest('/api/me/workspaces/switch', 'POST', { workspaceId: 'provider' }).catch(() => null)
          reloadWorkspaces()
        }
        profile.reload()
      }} />}
    {!!quotes.data?.length && <section className={`mt-5 ${panel}`}><h2 className="text-xl font-semibold text-[#163e35]">Submitted quotations</h2>
      <ul className="mt-3 space-y-3">{quotes.data.map(quote => <li key={quote.id}><Link className="underline" href={`/marketplace/quotations/${quote.id}`}>{quote.title}</Link> · M{quote.amount} · {quote.status}</li>)}</ul></section>}
  </>
}

function QuoteComparison({ id }: { id: string }) {
  const quotes = useAccountResource<Quote[]>(`/api/marketplace/jobs/${id}/quotations`)
  const [sort, setSort] = useState('price')
  const ordered = sort === 'newest' ? quotes.data?.toSorted((a, b) => b.createdAt.localeCompare(a.createdAt)) : quotes.data
  return <div className="mt-4 space-y-3">
    <Feedback text={quotes.loading ? 'Loading quotations…' : quotes.error} error={!!quotes.error} />
    {quotes.data?.length === 0 && <p className="text-sm text-slate-600">No quotations yet.</p>}
    {ordered && ordered.length > 1 && <label className="block max-w-xs text-sm font-semibold">Sort quotations
      <select className={field} value={sort} onChange={event => setSort(event.target.value)}>
        <option value="price">Lowest price</option><option value="newest">Newest first</option>
      </select>
    </label>}
    {ordered?.map(quote => <article key={quote.id} className="rounded-lg border border-slate-200 p-4">
      <h3 className="font-semibold">{quote.providerName} · M{quote.amount}</h3>
      <p className="mt-1 text-sm">{quote.isVerified ? 'Verified provider · ' : ''}{quote.status} · Valid until {new Date(quote.validUntil).toLocaleDateString('en-LS')}</p><p className="my-2 whitespace-pre-wrap break-words text-sm">{quote.description}</p>
      <div className="flex flex-wrap gap-2"><Link className={quiet} href={`/marketplace/quotations/${quote.id}`}>Review quotation</Link>{quote.businessPhone && <a className={action} href={`tel:${quote.businessPhone}`}>Call {quote.businessPhone}</a>}
        {quote.providerSlug && <Link className={quiet} href={`/marketplace/providers/${quote.providerSlug}`}>View provider profile</Link>}</div>
    </article>)}
  </div>
}

export function CustomerJobs() {
  const jobs = useAccountResource<Job[]>('/api/marketplace/jobs/mine')
  const change = useAction()
  const [selected, setSelected] = useState<string>()
  const [editing, setEditing] = useState<Job>()
  const [contactVersion, setContactVersion] = useState(0)
  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = event.currentTarget
    const data = new FormData(form)
    const deadline = new Date(String(data.get('deadline')))
    if (Number.isNaN(deadline.valueOf())) return
    const path = editing ? `jobs/${editing.id}` : 'jobs'
    if (await change.run(path, editing ? 'PATCH' : 'POST', {
      title: data.get('title'), description: data.get('description'), district: data.get('district'),
      category: data.get('category'), budget: data.get('budget') ? Number(data.get('budget')) : null, deadline: deadline.toISOString(),
      contact: editing ? undefined : readJobContact(data),
    })) { form.reset(); setContactVersion(version => version + 1); setEditing(undefined); jobs.reload() }
  }
  async function transition(id: string, next: string) {
    if (await change.run(`jobs/${id}/${next}`)) jobs.reload()
  }
  return <>
    <WorkspaceTitle title="My marketplace jobs" intro="Describe the work and choose a district. Your account details never appear on the public job board." />
    <form key={editing?.id ?? 'new'} method="post" onSubmit={create} className={`${panel} mb-6 grid max-w-3xl gap-4`}>
      <h2 className="text-xl font-semibold text-[#163e35]">{editing ? 'Edit draft' : 'Draft a job'}</h2>
      <label className="text-sm font-semibold">Title<input name="title" maxLength={100} className={field} required defaultValue={editing?.title} /></label>
      <label className="text-sm font-semibold">Description<textarea name="description" maxLength={2500} className={field} rows={4} required defaultValue={editing?.description}
        aria-describedby="job-privacy" /></label>
      <p id="job-privacy" className="text-sm text-slate-600">Leave out your name, phone number, email and exact street address.</p>
      <DistrictCategory district={editing?.district} category={editing?.category} />
      <label className="text-sm font-semibold">Quotation deadline<input name="deadline" type="datetime-local" className={field} required
        defaultValue={editing ? new Date(new Date(editing.deadline).valueOf() - new Date(editing.deadline).getTimezoneOffset() * 60000).toISOString().slice(0,16) : undefined} /></label>
      <label className="text-sm font-semibold">Budget in LSL (optional)<input name="budget" type="number" min="1" max="100000000" step="0.01" className={field} defaultValue={editing?.budget ?? undefined} /></label>
      {!editing && <ContactFields key={contactVersion} />}
      <Feedback text={change.message} error />
      <div className="flex flex-wrap gap-2"><button className={action} disabled={change.busy}>Save draft</button>
        {editing && <button type="button" className={quiet} onClick={() => setEditing(undefined)}>Cancel editing</button>}</div>
    </form>
    <Feedback text={jobs.loading ? 'Loading jobs…' : jobs.error} error={!!jobs.error} />
    <div className="grid gap-4">{jobs.data?.map(job => <article key={job.id} className={panel}>
      <h2 className="text-xl font-semibold text-[#163e35]">{job.title}</h2><p className="mt-1 text-sm">{job.status} · {job.district}</p>
      <p className="my-2 whitespace-pre-wrap break-words text-sm">{job.description}</p>
      <div className="flex flex-wrap gap-2">
        {job.status === 'Draft' && <><button className={quiet} onClick={() => setEditing(job)}>Edit draft</button>
          <button className={action} onClick={() => { if (window.confirm('Publish this anonymous job on the public job board?')) void transition(job.id, 'publish') }} disabled={change.busy}>Publish job</button></>}
        {job.status === 'Open' && <button className={quiet} onClick={() => transition(job.id, 'close')} disabled={change.busy}>Close to new quotes</button>}
        {['Open','Draft'].includes(job.status) && <button className={quiet} onClick={() => { if (window.confirm('Cancel this job?')) void transition(job.id, 'cancel') }} disabled={change.busy}>Cancel job</button>}
        {job.status !== 'Draft' && <button className={quiet} onClick={() => setSelected(selected === job.id ? undefined : job.id)} aria-expanded={selected === job.id}>View quotations</button>}
      </div>
      {selected === job.id && <QuoteComparison id={job.id} />}
      {['Draft', 'Open', 'Awarded'].includes(job.status) && <JobContactPreferences id={job.id} />}
      <MarketplacePhotos jobId={job.id} editable={job.status === 'Draft'} />
    </article>)}</div>
  </>
}

export function ProviderReview() {
  const { user } = useWorkspaceProfile()
  const queue = useAccountResource<Provider[]>('/api/marketplace/providers/review-queue')
  const change = useAction()
  async function review(id: string, decision: string) {
    if (await change.run(`providers/${id}/${decision}`)) queue.reload()
  }
  return <>
    <WorkspaceTitle title="Provider publication review" intro="Review submitted profiles before they appear in the public marketplace." />
    <Feedback text={queue.loading ? 'Loading review queue…' : queue.error || change.message} error={!!(queue.error || change.message)} />
    {queue.data?.length === 0 && <p>No profiles are waiting for review.</p>}
    <div className="grid gap-4">{queue.data?.map(provider => <article key={provider.id} className={panel}>
      <h2 className="text-xl font-semibold">{provider.name}</h2><p>{provider.type} · {provider.district}</p>
      <p className="my-3 whitespace-pre-wrap break-words">{provider.description}</p>
      <p className="mb-3 flex flex-wrap gap-3 text-sm">
        {provider.businessPhone && <a className="underline" href={`tel:${provider.businessPhone}`}>Call {provider.businessPhone}</a>}
        {provider.businessEmail && <a className="underline" href={`mailto:${encodeURIComponent(provider.businessEmail)}`}>{provider.businessEmail}</a>}
      </p>
      <div className="flex flex-wrap gap-2"><button disabled={change.busy} className={action} onClick={() => review(provider.id, 'publish')}>Publish</button>
        <button disabled={change.busy} className={quiet} onClick={() => review(provider.id, 'request-changes')}>Request changes</button></div>
    </article>)}</div>
    {user.roles.includes('SuperAdmin') && <ProviderDirectoryAdmin />}
  </>
}
