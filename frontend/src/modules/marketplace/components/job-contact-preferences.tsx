'use client'

import Link from 'next/link'
import Image from 'next/image'
import { useEffect, useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet } from '@/modules/identity/components/workspace-shell'

const channels = [['phone', 'Phone calls'], ['whatsapp', 'WhatsApp'], ['email', 'Email']] as const
type Channel = typeof channels[number][0]
type Contact = Partial<Record<Channel, string>> & { sharePhotos?: boolean }

export function readJobContact(data: FormData) {
  return { ...Object.fromEntries(channels.map(([key]) => [key, data.has(key + 'Enabled') ? data.get(key) : null])),
    sharePhotos: data.has('sharePhotos') }
}

export function JobContactPreferences({ id }: { id: string }) {
  const path = `/api/marketplace/jobs/${id}/contact-preferences`
  const audit = useAccountResource<{ providerId: string; name: string; methods: string; blocked: boolean }[]>(
    `/api/marketplace/jobs/${id}/contact-reveals`)
  const settings = useAccountResource<Contact | null>(path)
  const [feedback, setFeedback] = useState('')
  const [error, setError] = useState(false)
  const [busy, setBusy] = useState(false)

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    setBusy(true)
    try {
      const contact = readJobContact(data)
      const result = await sessionRequest(path, 'PUT', contact)
      setError(!result.ok)
      setFeedback(result.ok ? 'Contact preferences saved.' : await responseMessage(result))
      if (result.ok) settings.reload()
    } catch { setError(true); setFeedback('Unable to save contact preferences.') }
    finally { setBusy(false) }
  }

  async function block(providerId: string) {
    try {
      const result = await sessionRequest(`/api/marketplace/jobs/${id}/contact-reveals/${providerId}/block`, 'POST')
      if (result.ok) audit.reload()
      else { setError(true); setFeedback(await responseMessage(result)) }
    } catch { setError(true); setFeedback('Unable to block future reveals.') }
  }

  return <details className="mt-4">
    <summary className="cursor-pointer font-semibold">Customer contact preferences</summary>
    <p className="my-2 text-sm">Choose how eligible Konaki Pro service providers may contact you regarding this job. Turning a method off stops future reveals. A provider may already have saved information they viewed.</p>
    <Feedback text={settings.error || feedback} error={!!settings.error || error} />
    {settings.data !== undefined && <PreferenceFields initial={settings.data} save={save} busy={busy} />}
    {!!audit.data?.length && <div className="mt-4">
      <h3 className="font-semibold">Providers who revealed contact details</h3>
      <ul className="space-y-2">{audit.data.map(item => <li key={item.providerId} className="flex flex-wrap items-center gap-3">
        <span>{item.name} · {item.methods}</span>
        {item.blocked ? <span>Blocked</span> : <button type="button" className={quiet} onClick={() => void block(item.providerId)}>Block future reveals</button>}
      </li>)}</ul>
    </div>}
  </details>
}

function PreferenceFields({ initial, save, busy }: {
  initial: Contact | null; save: (event: FormEvent<HTMLFormElement>) => void; busy: boolean
}) {
  return <form method="post" onSubmit={save} className="grid gap-3">
    <ContactFields initial={initial} />
    <button className={quiet} disabled={busy}>Save contact preferences</button>
  </form>
}

export function ContactFields({ initial }: { initial?: Contact | null }) {
  const [enabled, setEnabled] = useState<Contact>(() => initial ?? {})
  return <fieldset>
    <legend className="text-sm font-semibold">Choose how eligible Konaki Pro providers may contact you about this job</legend>
    {channels.map(([key, label]) => <div key={key}>
      <label className="flex min-h-11 items-center gap-2">
        <input type="checkbox" name={key + 'Enabled'} checked={enabled[key] !== undefined && enabled[key] !== null}
          onChange={event => setEnabled(current => ({ ...current, [key]: event.target.checked ? initial?.[key] ?? '' : undefined }))} /> Share {label}
      </label>
      {enabled[key] !== undefined && enabled[key] !== null && <input className={field} aria-label={label}
        name={key} required type={key === 'email' ? 'email' : 'tel'} pattern={key === 'email' ? undefined : '\\+[1-9][0-9]{6,14}'}
        placeholder={key === 'email' ? 'you@example.com' : '+266…'} defaultValue={initial?.[key]} />}
    </div>)}
    <label className="flex min-h-11 items-center gap-2">
      <input type="checkbox" name="sharePhotos" defaultChecked={initial?.sharePhotos} /> Share job photos with matching providers
    </label>
  </fieldset>
}

export function CustomerContact({ id }: { id: string }) {
  const [contact, setContact] = useState<Contact>()
  const [notice, setNotice] = useState('')
  const [upgrade, setUpgrade] = useState(false)
  const [busy, setBusy] = useState(false)
  useEffect(() => {
    if (!contact) return
    const hide = () => { if (document.hidden) setContact(undefined) }
    const clear = () => setContact(undefined)
    const timeout = window.setTimeout(clear, 30000)
    window.addEventListener('pagehide', clear)
    document.addEventListener('visibilitychange', hide)
    return () => { window.clearTimeout(timeout); window.removeEventListener('pagehide', clear); document.removeEventListener('visibilitychange', hide) }
  }, [contact])

  async function reveal() {
    setBusy(true); setContact(undefined); setNotice(''); setUpgrade(false)
    try {
      const response = await sessionRequest(`/api/marketplace/jobs/${id}/reveal-contact`, 'POST')
      const body = await response.json().catch(() => ({}))
      if (response.ok) setContact(body)
      else {
        setUpgrade(body.code === 'SUBSCRIPTION_UPGRADE_REQUIRED')
        setNotice(body.message ?? 'Contact details are unavailable for this job.')
      }
    } catch { setNotice('Contact details could not be loaded.') }
    finally { setBusy(false) }
  }
  return <section className={`${panel} mb-4 space-y-3`}>
    <h2 className="text-lg font-semibold">Konaki customer</h2>
    <p className="text-sm">Eligible Pro providers can reveal contact methods the customer chooses to share.</p>
    <button className={action} onClick={() => void reveal()} disabled={busy}>{busy ? 'Checking…' : 'Reveal contact details'}</button>
    <Feedback text={notice} />
    {upgrade && <Link className={quiet} href="/marketplace/billing">Explore Pro</Link>}
    {channels.map(([key,label]) => {
      const value = contact?.[key]
      if (!value) return null
      const href = key === 'email' ? `mailto:${encodeURIComponent(value)}` : key === 'whatsapp' ? `https://wa.me/${value.slice(1)}` : `tel:${value}`
      return <div key={key} className="flex flex-wrap items-center gap-2">
        <a className={quiet} href={href}>{label} · {value}</a>
        {typeof navigator !== 'undefined' && navigator.clipboard && <button className={quiet} onClick={() =>
          void navigator.clipboard.writeText(value).then(() => setNotice('Copied.'), () => setNotice('Could not copy.'))}>Copy</button>}
      </div>
    })}
  </section>
}


export function OpportunityPhotos({ id }: { id: string }) {
  const path = `/api/marketplace/jobs/${id}/opportunity-photos`
  const photos = useAccountResource<{ id: string }[]>(path)
  if (!photos.data?.length) return null
  return <section className="mt-5"><h2 className="font-semibold">Job photos shared by the customer</h2>
    <div className="mt-3 grid gap-3 sm:grid-cols-2">{photos.data.map((photo, index) => <a key={photo.id} href={`${path}/${photo.id}`}
      className="relative block aspect-video overflow-hidden rounded-lg bg-slate-100">
      <Image src={`${path}/${photo.id}?thumbnail=true`} alt={`Shared job photo ${index + 1}`} fill sizes="(max-width: 640px) 100vw, 360px" className="object-cover" unoptimized />
    </a>)}</div>
  </section>
}
