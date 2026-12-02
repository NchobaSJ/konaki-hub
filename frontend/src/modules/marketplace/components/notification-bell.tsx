'use client'

import Link from 'next/link'
import { usePathname } from 'next/navigation'
import { useEffect, useRef, useState } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { MarketIcon } from './market-icons'

const endpoint = '/api/marketplace/notifications'
const labels: Record<string, string> = {
  JobDeleted: 'The customer deleted a job you bid on',
  JobRemovedByModeration: 'An administrator removed a job you bid on',
  YourJobRemovedByModeration: 'An administrator removed your job post',
  QuotationReceived: 'New quotation received',
  QuotationRevised: 'A provider revised their quotation',
  QuotationWithdrawn: 'A provider withdrew their quotation',
  BookingConfirmed: 'Your appointment was confirmed',
  BookingTimeDeclined: 'Your provider declined the proposed time',
  BookingRescheduleRequested: 'Your provider requested a new time',
  BookingCancelled: 'Your provider cancelled the booking',
  BookingCompletionRequested: 'Your provider marked the work complete',
}

type Notice = { id: string; kind: string; jobTitle: string; href: string | null; createdAt: string; readAt: string | null }
type Inbox = { items: Notice[]; unread: number }

export function NotificationBell({ signedIn }: { signedIn: boolean }) {
  const menu = useRef<HTMLDetailsElement>(null)
  const pathname = usePathname()
  const [inbox, setInbox] = useState<Inbox>()
  const [version, setVersion] = useState(0)
  const [error, setError] = useState('')
  const [sessionExpired, setSessionExpired] = useState(false)
  const [readError, setReadError] = useState('')
  const [marking, setMarking] = useState(false)

  useEffect(() => {
    if (!signedIn) return
    let active = true
    let loading = false
    async function refresh() {
      if (loading || document.hidden) return
      loading = true
      try {
        const response = await sessionRequest(endpoint)
        if (response.status === 401) {
          if (active) {
            setInbox(undefined)
            setError('')
            setSessionExpired(true)
          }
          return
        }
        if (!response.ok) throw new Error()
        const data: Inbox = await response.json()
        if (active) {
          setInbox(data)
          setError('')
          setSessionExpired(false)
        }
      } catch {
        if (active) setError('Unable to load notifications.')
      } finally { loading = false }
    }
    void refresh()
    const timer = window.setInterval(refresh, 30_000)
    document.addEventListener('visibilitychange', refresh)
    return () => {
      active = false
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', refresh)
    }
  }, [signedIn, version])

  useEffect(() => {
    const details = menu.current
    if (!details) return
    details.open = false
    function closeOutside(event: PointerEvent) {
      if (details?.open && event.target instanceof Node && !details.contains(event.target)) details.open = false
    }
    document.addEventListener('pointerdown', closeOutside)
    return () => document.removeEventListener('pointerdown', closeOutside)
  }, [pathname])

  async function markRead(id?: string) {
    setMarking(true)
    setReadError('')
    try {
      const response = await sessionRequest(`${endpoint}/${id ? `${id}/read` : 'read-all'}`, 'POST')
      if (!response.ok) throw new Error()
      setVersion(value => value + 1)
    } catch {
      setReadError('Unable to mark notifications as read.')
    } finally { setMarking(false) }
  }

  const unread = signedIn ? inbox?.unread ?? 0 : 0
  return <details ref={menu} className="relative shrink-0 justify-self-end"
    onToggle={event => { if (signedIn && event.currentTarget.open) setVersion(value => value + 1) }}
    onKeyDown={event => {
      if (event.key === 'Escape' && menu.current?.open) {
        menu.current.open = false
        menu.current.querySelector('summary')?.focus()
      }
    }}>
    <summary className="relative grid size-11 cursor-pointer list-none place-items-center rounded-xl bg-emerald-50 text-[#163e35] hover:bg-emerald-100 focus-visible:outline-2 focus-visible:outline-offset-2 [&::-webkit-details-marker]:hidden"
      aria-label={unread ? `Notifications, ${unread} unread` : 'Notifications'}>
      <MarketIcon name="bell" />
      {unread > 0 && <span aria-hidden="true" className="absolute -right-1 -top-1 rounded-full bg-[#163e35] px-1.5 py-0.5 text-[11px] text-white">{unread > 99 ? '99+' : unread}</span>}
    </summary>
    <section aria-label="Notifications" className="absolute right-0 top-full z-50 mt-2 max-h-[65dvh] w-[min(20rem,calc(100vw-2.5rem))] overflow-auto rounded-xl border border-slate-200 bg-white p-3 shadow-lg">
      <div className="flex flex-wrap items-center justify-between gap-2 px-2">
        <h2 className="font-semibold text-[#163e35]">Notifications</h2>
        {unread > 0 && <button type="button" disabled={marking} className="min-h-11 text-sm font-semibold text-[#163e35] underline"
          onClick={() => void markRead()}>Mark all as read</button>}
      </div>
      {!signedIn || sessionExpired ? <p className="p-2 text-sm"><Link href={`/login?returnTo=${encodeURIComponent(pathname)}`} className="font-semibold text-[#163e35] underline">{sessionExpired ? 'Sign in again' : 'Sign in'}</Link> to see your notifications.</p> : <>
      {error && <div className="p-2 text-sm">
        <p role="alert" className="text-red-800">{error}</p>
        <button type="button" className="min-h-11 font-semibold text-[#163e35] underline"
          onClick={() => setVersion(value => value + 1)}>Retry</button>
      </div>}
      {readError && <p role="alert" className="p-2 text-sm text-red-800">{readError}</p>}
      {!inbox && !error && <p role="status" className="p-2 text-sm">Loading notifications…</p>}
      {inbox?.items.length === 0 && <p className="p-2 text-sm text-slate-600">No notifications yet.</p>}
      <ul className="grid gap-1">
        {inbox?.items.map(notice => {
          const content = <>
            <span className="block font-semibold">{labels[notice.kind] ?? 'Marketplace update'}</span>
            <span className="block break-words text-slate-700">{notice.jobTitle}</span>
            <time className="text-xs text-slate-600" dateTime={notice.createdAt}>{new Date(notice.createdAt).toLocaleString('en-LS')}</time>
          </>
          return <li key={notice.id} className={`rounded-lg text-sm ${notice.readAt ? '' : 'bg-emerald-50'}`}>
            {notice.href ? <Link className="block rounded-lg p-2 hover:underline" href={notice.href} onClick={() => {
              if (!notice.readAt) void markRead(notice.id)
              if (menu.current) menu.current.open = false
            }}>{content}</Link> : <div className="p-2">
              {content}
              {!notice.readAt && <button type="button" disabled={marking} className="block min-h-11 font-semibold text-[#163e35] underline"
                onClick={() => void markRead(notice.id)}>Mark as read</button>}
            </div>}
          </li>
        })}
      </ul>
      </>}
    </section>
  </details>
}
