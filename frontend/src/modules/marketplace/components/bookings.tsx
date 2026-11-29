'use client'

import Link from 'next/link'
import { useEffect, useState, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { CustomerContact } from './job-contact-preferences'
import { BookingAvailability } from './provider-calendar'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'

const base = '/api/marketplace/bookings'
type Booking = { jobId: string; isOpenJob: boolean; id: string; title: string; status: string; amount: number; customer: boolean; providerName: string; businessPhone: string | null; quotationId: string; proposedAt: string | null; version: number; rescheduleAt: string | null; rescheduleByCustomer: boolean | null; completedAt: string | null; cancellationReason: string | null; durationMinutes: number; hasReview: boolean; hasReviewResponse: boolean }
type Award = { jobId: string; selected: boolean; readAt: string | null }
const labels: Record<string, string> = { AwaitingSchedule: 'Awaiting proposed time', Proposed: 'Awaiting provider confirmation', Confirmed: 'Confirmed', CompletionRequested: 'Awaiting customer completion confirmation', Completed: 'Completed', Cancelled: 'Cancelled' }

export function Bookings() {
  const bookings = useAccountResource<Booking[]>(base + '/mine')
  const awards = useAccountResource<Award[]>(base + '/awards')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 30000)
    return () => window.clearInterval(timer)
  }, [])
  async function update(path: string, method: string, data?: object, absolute = false) {
    setBusy(true)
    setError('')
    try {
      const result = await sessionRequest(absolute ? path : base + path, method, data)
      if (result.ok) {
        if (path.startsWith('/awards/')) awards.reload()
        else bookings.reload()
      } else setError(await responseMessage(result))
    } catch {
      setError('Konaki could not update the booking. Try again.')
    } finally { setBusy(false) }
  }
  function propose(event: FormEvent<HTMLFormElement>, booking: Booking) {
    event.preventDefault()
    const date = new Date(`${new FormData(event.currentTarget).get('start')}:00+02:00`)
    if (Number.isNaN(date.getTime()) || date <= new Date()) {
      setError('Choose a future appointment time.')
      return
    }
    if (booking.status === 'Confirmed') {
      void update(`/${booking.id}/reschedule`, 'PUT', { proposedAt: date.toISOString(), version: booking.version })
    } else {
      void update(`/${booking.id}/schedule`, 'PUT', { proposedAt: date.toISOString(), expectedAt: booking.proposedAt })
    }
  }

  function feedbackForm(event: FormEvent<HTMLFormElement>, booking: Booking, mode: 'cancel' | 'review' | 'response') {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const message = String(data.get('message'))
    if (mode === 'cancel') {
      if (window.confirm('Cancel this booking?')) void update(`/${booking.id}/cancel`, 'POST', { version: booking.version, reason: message })
    } else if (mode === 'response') {
      void update(`/api/marketplace/reviews/${booking.id}/response`, 'POST', { response: message }, true)
    } else {
      void update(`/${booking.id}/review`, 'POST', { rating: Number(data.get('rating')), comment: message })
    }
  }

  return <div className="space-y-4">
    <WorkspaceTitle title="Bookings" intro="Schedule an accepted quotation and confirm when the work is complete." />
    <Feedback text={error || bookings.error || awards.error || (bookings.loading ? 'Loading bookings…' : '')} error={!!(error || bookings.error || awards.error)} />
    {!!awards.data?.length && <section className={panel}>
      <h2 className="text-xl font-semibold text-[#163e35]">Quotation outcomes</h2>
      <ul>{awards.data.map(item => <li key={item.jobId} className="flex flex-wrap items-center gap-3 py-2">
        <span>{item.selected ? 'Your quotation was accepted. See your bookings below.' : 'The customer chose another quotation.'}</span>
        {!item.readAt && <button className={quiet} disabled={busy} onClick={() => void update(`/awards/${item.jobId}/read`, 'POST')}>Mark as read</button>}
      </li>)}</ul>
    </section>}
    {bookings.data?.length === 0 && <p className={panel}>Accepted quotations will appear here.</p>}
    {bookings.data?.map(booking => {
      const future = !!booking.proposedAt && new Date(booking.proposedAt).getTime() > now
      const reschedulePending = !!booking.rescheduleAt && new Date(booking.rescheduleAt).getTime() > now
      const canRespond = booking.status === 'Confirmed' && booking.rescheduleAt && booking.rescheduleByCustomer !== booking.customer
      const canPropose = booking.status === 'Confirmed'
        ? future && (!reschedulePending || booking.rescheduleByCustomer === booking.customer)
        : booking.customer && ['AwaitingSchedule', 'Proposed'].includes(booking.status)
      return <section key={booking.id} className={panel}>
        <h2 className="text-xl font-semibold text-[#163e35]">{booking.title}</h2>
        <p className="my-2 text-sm">{booking.customer ? booking.providerName : 'Konaki customer'} · M{booking.amount.toFixed(2)} · {labels[booking.status]}</p>
        {booking.proposedAt && <p className="mb-2">Appointment (Lesotho time) · {new Date(booking.proposedAt).toLocaleString('en-LS', { timeZone: 'Africa/Maseru' })}</p>}
        {booking.rescheduleAt && <p className="mb-2">Proposed new time · {new Date(booking.rescheduleAt).toLocaleString('en-LS', { timeZone: 'Africa/Maseru' })}. The confirmed appointment remains in effect.</p>}
        {booking.cancellationReason && <p className="mb-2 whitespace-pre-wrap break-words">Cancellation reason · {booking.cancellationReason}</p>}
      {!booking.customer && booking.isOpenJob && booking.status !== "Cancelled" && <CustomerContact id={booking.jobId} />}
      {booking.completedAt && <p className="mb-2">Completed · {new Date(booking.completedAt).toLocaleString('en-LS')}</p>}
        <div className="flex flex-wrap gap-2">
          <Link className={quiet} href={`/marketplace/quotations/${booking.quotationId}`}>View agreed quotation</Link>
          {booking.businessPhone && <a className={quiet} href={`tel:${booking.businessPhone}`}>Call {booking.businessPhone}</a>}
          {!booking.customer && booking.status === 'Proposed' && <>
            <button className={action} disabled={busy} onClick={() => void update(`/${booking.id}/confirm`, 'POST', { proposedAt: booking.proposedAt })}>Confirm time</button>
            <button className={quiet} disabled={busy} onClick={() => void update(`/${booking.id}/decline`, 'POST', { proposedAt: booking.proposedAt })}>Decline time</button>
          </>}
        </div>
        {canRespond && <div className="mt-3 flex flex-wrap gap-2">
          {future && reschedulePending && <button className={action} disabled={busy} onClick={() => void update(`/${booking.id}/reschedule/respond`, 'POST', { version: booking.version, accepted: true })}>Accept new time</button>}
          <button className={quiet} disabled={busy} onClick={() => void update(`/${booking.id}/reschedule/respond`, 'POST', { version: booking.version, accepted: false })}>Decline new time</button>
        </div>}
        {!booking.customer && booking.status === 'Confirmed' && !future && <button className={`mt-3 ${action}`} disabled={busy}
          onClick={() => void update(`/${booking.id}/completion`, 'POST', { version: booking.version })}>Mark work complete</button>}
        {booking.customer && booking.status === 'CompletionRequested' && <div className="mt-3 flex flex-wrap gap-2">
          <button className={action} disabled={busy} onClick={() => void update(`/${booking.id}/completion/respond`, 'POST', { version: booking.version, accepted: true })}>Confirm work completed</button>
          <button className={quiet} disabled={busy} onClick={() => void update(`/${booking.id}/completion/respond`, 'POST', { version: booking.version, accepted: false })}>Work is still outstanding</button>
        </div>}
        {canPropose && <BookingAvailability id={booking.id} />}
      {canPropose && <form method="post" onSubmit={event => propose(event, booking)} className="mt-3">
          <label className="block text-sm font-semibold">{booking.status === 'Confirmed' ? 'Propose a new time (Lesotho time)' : 'Propose a time (Lesotho time)'}<input name="start" type="datetime-local" className={field} required /></label>
          <button className={action} disabled={busy}>Send proposed time</button>
        </form>}
      {(['AwaitingSchedule', 'Proposed'].includes(booking.status) || (booking.status === 'Confirmed' && future)) &&
        <details className="mt-3"><summary className="cursor-pointer font-semibold">Cancel booking</summary>
          <form method="post" onSubmit={event => feedbackForm(event, booking, 'cancel')} className="mt-2">
            <label className="block text-sm font-semibold">Reason<textarea name="message" className={field} required maxLength={500} /></label>
            <button className={quiet} disabled={busy}>Cancel booking</button>
          </form>
        </details>}
      {booking.status === 'Completed' && ((booking.customer && !booking.hasReview) || (!booking.customer && booking.hasReview && !booking.hasReviewResponse)) &&
        <form method="post" className="mt-3" onSubmit={event => feedbackForm(event, booking, booking.customer ? 'review' : 'response')}>
          {booking.customer && <label className="block text-sm font-semibold">Rating
            <select name="rating" className={field} defaultValue="" required>
              <option value="" disabled>Choose a rating</option>
              {[5, 4, 3, 2, 1].map(rating => <option key={rating} value={rating}>{rating} out of 5</option>)}
            </select>
          </label>}
          <label className="block text-sm font-semibold">{booking.customer ? 'Public review' : 'Public response'}
            <textarea name="message" className={field} required maxLength={1000} />
          </label>
          <p className="my-2 text-sm">Leave out contact details and exact addresses.</p>
          <button className={action} disabled={busy}>{booking.customer ? 'Publish review' : 'Publish response'}</button>
        </form>}
      </section>
    })}
  </div>
}
