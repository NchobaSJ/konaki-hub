'use client'

import Link from 'next/link'
import { useRef, useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'

const endpoint = '/api/marketplace/calendar'
type Window = { startsAt: string; endsAt: string }
type Calendar = { durationMinutes: number; noticeMinutes: number; bufferMinutes: number; windows: Window[] }

const maseru = new Intl.DateTimeFormat('en-LS', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Maseru' })
function inputTime(value: string) {
  return value ? new Date(new Date(value).getTime() + 2 * 60 * 60000).toISOString().slice(0, 16) : ''
}

export function ProviderCalendar() {
  const resource = useAccountResource<Calendar | null>(endpoint)
  return <>
    <WorkspaceTitle title="Provider calendar" intro="Set the dates and times when you can accept appointments. Times are shown in Lesotho time." />
    <Feedback text={resource.error || (resource.loading ? 'Loading calendar…' : '')} error={!!resource.error} />
    {resource.data !== undefined && <CalendarForm initial={resource.data} />}
    {resource.error && <Link className={quiet} href="/marketplace/provider">Open provider profile</Link>}
  </>
}

function CalendarForm({ initial }: { initial: Calendar | null }) {
  const [enabled, setEnabled] = useState(initial !== null)
  const [windows, setWindows] = useState(() => (initial?.windows ?? [])
    .filter(window => new Date(window.endsAt) > new Date()).map((window, id) => ({ ...window, id })))
  const nextId = useRef(initial?.windows.length ?? 0)
  const [busy, setBusy] = useState(false)
  const [feedback, setFeedback] = useState('')
  const [failed, setFailed] = useState(false)

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const starts = data.getAll('starts')
    const ends = data.getAll('ends')
    setBusy(true)
    setFeedback('')
    try {
      const result = await sessionRequest(endpoint, 'PUT', {
        enabled, durationMinutes: enabled ? Number(data.get('duration')) : 60,
        noticeMinutes: enabled ? Number(data.get('notice')) : 0, bufferMinutes: enabled ? Number(data.get('buffer')) : 0,
        windows: enabled ? starts.map((start, index) => ({
          startsAt: new Date(`${start}:00+02:00`).toISOString(), endsAt: new Date(`${ends[index]}:00+02:00`).toISOString(),
        })) : [],
      })
      setFailed(!result.ok)
      setFeedback(result.ok ? 'Calendar saved.' : await responseMessage(result))
    } catch {
      setFailed(true)
      setFeedback('Unable to save the calendar.')
    } finally { setBusy(false) }
  }

  return <form method="post" className={`${panel} space-y-4`} onSubmit={save}>
    <label className="flex min-h-11 items-center gap-2 font-semibold">
      <input type="checkbox" checked={enabled} onChange={event => setEnabled(event.target.checked)} /> Only confirm appointments within these availability windows
    </label>
    {enabled && <>
      <div className="grid gap-3 sm:grid-cols-3">
        <label>Duration (minutes)<input className={field} name="duration" type="number" min={15} max={480} defaultValue={initial?.durationMinutes ?? 60} required /></label>
        <label>Minimum notice (minutes)<input className={field} name="notice" type="number" min={0} max={10080} defaultValue={initial?.noticeMinutes ?? 0} required /></label>
        <label>Buffer (minutes)<input className={field} name="buffer" type="number" min={0} max={240} defaultValue={initial?.bufferMinutes ?? 0} required /></label>
      </div>
      {windows.map(window => <div className="grid items-end gap-2 sm:grid-cols-[1fr_1fr_auto]" key={window.id}>
        <label>From<input className={field} name="starts" type="datetime-local" defaultValue={inputTime(window.startsAt)} required /></label>
        <label>Until<input className={field} name="ends" type="datetime-local" defaultValue={inputTime(window.endsAt)} required /></label>
        <button type="button" className={quiet} onClick={() => setWindows(rows => rows.filter(row => row.id !== window.id))}>Remove</button>
      </div>)}
      {!windows.length && <p className="text-sm">With no windows, new times cannot be confirmed.</p>}
      <button type="button" className={quiet} disabled={windows.length >= 90} onClick={() => {
        const id = nextId.current++
        setWindows(rows => [...rows, { id, startsAt: '', endsAt: '' }])
      }}>Add availability window</button>
    </>}
    <Feedback text={feedback} error={failed} />
    <button className={action} disabled={busy}>Save calendar</button>
  </form>
}

export function BookingAvailability({ id }: { id: string }) {
  const resource = useAccountResource<Calendar | null>(`${endpoint}/booking/${id}`)
  const windows = resource.data?.windows ?? []
  return <details className="my-3 text-sm">
    <summary className="cursor-pointer font-semibold">Provider availability (Lesotho time)</summary>
    {resource.loading ? <p>Loading availability…</p> : resource.error ? <p>Availability could not be loaded.</p> :
      resource.data === null ? <p>The provider confirms times individually.</p> :
      windows.length === 0 ? <p>No availability windows are currently set.</p> :
      <ul className="mt-2 space-y-1">{windows.map((window, index) => <li key={index}>{maseru.formatRange(new Date(window.startsAt), new Date(window.endsAt))}</li>)}</ul>}
  </details>
}
