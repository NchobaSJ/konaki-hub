'use client'

import { categories } from '../data/demo-providers'
import { useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet } from '@/modules/identity/components/workspace-shell'

type Entry = {
  id: string; kind: 'listing' | 'project'; title: string; description: string; category: string;
  pricing?: string; price?: number; delivery?: string; duration?: string; photoIds: string[]; status: string;
}
type Photo = { id: string; purpose: string; status: string }
const pricing = { Fixed: 'Fixed price', StartingFrom: 'Starting from', Hourly: 'Hourly', Daily: 'Daily', Quote: 'Request quotation' }

export function ProviderOfferings({ providerId, category }: { providerId: string; category: string }) {
  const base = `/api/marketplace/providers/${providerId}`
  const entries = useAccountResource<Entry[]>(base + '/offerings/manage')
  const billing = useAccountResource<{ active: { categories: string[] } | null; graceCategories: string[] }>(`/api/marketplace/billing/providers/${providerId}`)
  const photos = useAccountResource<Photo[]>(base + '/photos/manage')
  const [editing, setEditing] = useState<Entry>()
  const [kind, setKind] = useState<Entry['kind']>('listing')
  const [priceType, setPriceType] = useState('Quote')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  function start(item?: Entry) {
    setEditing(item)
    setKind(item?.kind ?? 'listing')
    setPriceType(item?.pricing ?? 'Quote')
    setError('')
    photos.reload()
  }

  async function run(path: string, method: string, body?: unknown) {
    setBusy(true); setError('')
    try {
      const result = await sessionRequest(base + '/offerings' + path, method, body)
      if (result.ok) { entries.reload(); return true }
      setError(await responseMessage(result))
    } catch { setError('Could not update the entry. Try again.') }
    finally { setBusy(false) }
    return false
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = event.currentTarget
    const values = new FormData(form)
    const body = {
      kind, title: values.get('title'), description: values.get('description'), photoIds: values.getAll('photos'),
      category: values.get('category') ?? category, pricing: kind === 'listing' ? priceType : null,
      price: kind === 'listing' && priceType !== 'Quote' ? Number(values.get('price')) : null,
      delivery: values.get('delivery'), duration: values.get('duration') || null,
    }
    if (await run(editing ? '/' + editing.id : '', editing ? 'PUT' : 'POST', body)) {
      form.reset(); start()
    }
  }

  const approved = photos.data?.filter(photo => photo.purpose === 'portfolio' && photo.status === 'Approved') ?? []
  return <section className={`mt-4 ${panel}`}>
    <h2 className="text-xl font-semibold text-[#163e35]">Service listings and portfolio projects</h2>
    <p className="my-2 text-sm text-slate-600">Describe a service or showcase completed work. Attach approved portfolio photos if available.</p>
    <button className={quiet} type="button" onClick={() => photos.reload()}>Refresh approved photos</button>
    <form key={editing?.id ?? 'create'} method="post" className="my-4 grid max-w-3xl gap-3" onSubmit={save}>
      <label className="text-sm font-semibold">Entry type<select className={field} value={kind}
        disabled={!!editing} onChange={event => setKind(event.target.value as Entry['kind'])}>
        <option value="listing">Service listing</option><option value="project">Portfolio project</option></select></label>
      <label className="text-sm font-semibold">Title<input className={field} name="title" required maxLength={100} defaultValue={editing?.title} /></label>
      <label className="text-sm font-semibold">Description<textarea className={field} name="description" rows={4} required maxLength={2000} defaultValue={editing?.description} /></label>
      {kind === 'listing' && <>
        <div className="grid gap-3 sm:grid-cols-2">
          <label className="text-sm font-semibold">Price type<select className={field} value={priceType} onChange={event => setPriceType(event.target.value)}>
            {Object.entries(pricing).map(([key,label]) => <option key={key} value={key}>{label}</option>)}</select></label>
          {priceType !== 'Quote' && <label className="text-sm font-semibold">Price in LSL<input className={field} name="price" type="number" required min="1" step="0.01" max="100000000" defaultValue={editing?.price} /></label>}
          <label className="text-sm font-semibold">Delivery<select className={field} name="delivery" defaultValue={editing?.delivery || 'OnSite'}>
            <option value="OnSite">On site</option><option value="Remote">Remote</option><option value="Both">On site or remote</option></select></label>
          <label className="text-sm font-semibold">Estimated duration<input className={field} name="duration" maxLength={80} defaultValue={editing?.duration} /></label>
        </div>
        <label className="text-sm font-semibold">Listing category<select className={field} name="category" defaultValue={editing?.category || category}>
          {categories.filter(([key]) => key === category || (billing.data?.active?.categories ?? billing.data?.graceCategories)?.includes(key)).map(([key,label]) =>
            <option key={key} value={key}>{label}</option>)}
        </select></label>
      </>}
      {!!approved.length && <fieldset><legend className="text-sm font-semibold">Approved portfolio photos</legend>
        {approved.map((photo,index) => <label className="flex min-h-11 items-center gap-2 text-sm" key={photo.id}>
          <input type="checkbox" name="photos" value={photo.id} defaultChecked={editing?.photoIds.includes(photo.id)} />
          <a target="_blank" rel="noreferrer" className="underline" href={`/api/marketplace/photos/${photo.id}/private`}>Preview photo {index + 1}</a>
        </label>)}</fieldset>}
      <div className="flex flex-wrap gap-2"><button className={action} disabled={busy}>{editing ? 'Save changes' : 'Save draft'}</button>
        {editing && <button type="button" className={quiet} onClick={() => start()}>Cancel editing</button>}</div>
    </form>
    <Feedback text={error || entries.error || photos.error} error />
    <ul className="space-y-3">{entries.data?.map(item => <li key={item.id} className="rounded-lg border p-3">
      <p className="font-semibold">{item.title}</p><p className="text-sm">{item.kind === 'project' ? 'Portfolio project' : 'Service listing'} · {item.status}</p>
      <div className="mt-2 flex flex-wrap gap-2">
        {['Draft','Paused'].includes(item.status) && <><button className={quiet} onClick={() => start(item)}>Edit</button>
          <button className={action} disabled={busy} onClick={() => void run(`/${item.id}/publish`, 'POST')}>Publish</button></>}
        {item.status === 'Published' && <button className={quiet} disabled={busy} onClick={() => void run(`/${item.id}/pause`, 'POST')}>Pause</button>}
        {item.status !== 'Archived' && <button className={quiet} disabled={busy}
          onClick={() => { if (window.confirm('Archive this entry?')) void run(`/${item.id}/archive`, 'POST') }}>Archive</button>}
      </div>
    </li>)}</ul>
  </section>
}
