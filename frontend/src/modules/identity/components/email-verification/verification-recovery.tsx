'use client'

import Link from 'next/link'
import { useEffect, useState, type FormEvent, type RefObject } from 'react'
import { useClientReady } from '../../hooks/use-client-ready'
import { resendAcknowledgement, useVerificationResend } from '../../hooks/use-verification-resend'
import { primaryAction, recoveryInput, secondaryAction, VerificationCard } from './verification-card'

export function VerificationRecovery({
  registeredEmail, headingRef,
}: {
  registeredEmail?: string
  headingRef: RefObject<HTMLHeadingElement | null>
}) {
  const ready = useClientReady()
  const [enteredEmail, setEnteredEmail] = useState('')
  const [resent, setResent] = useState(false)
  const { seconds, busy, error, resend } = useVerificationResend()

  useEffect(() => {
    if (resent) headingRef.current?.focus()
  }, [headingRef, resent])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const sent = await resend(registeredEmail ?? enteredEmail)
    if (sent) setResent(true)
  }

  const countdown = `0${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`
  return (
    <VerificationCard icon={resent ? 'mail' : 'alert'} headingRef={headingRef}
      title={resent ? 'Check your inbox' : 'Verification link unavailable'}
      description={resent ? <>
        <p>{resendAcknowledgement}</p>
        <p className="mt-2">Check your inbox and spam folder.</p>
      </> : <p>This verification link is invalid or has expired. Request a new link to activate your account.</p>}>
      <form method="post" action="/api/auth/resend-verification" onSubmit={handleSubmit}
        className="mt-6 space-y-3 text-left">
        {!resent && !registeredEmail && (
          <label className="block text-sm font-semibold text-gray-900">
            Email address
            <input type="email" required autoComplete="email" maxLength={256}
              className={`mt-2 ${recoveryInput}`} placeholder="Enter your registered email"
              value={enteredEmail} onChange={event => setEnteredEmail(event.target.value)} />
          </label>
        )}
        {resent && seconds > 0 ? (
          <p className="min-h-12 rounded-lg bg-slate-100 px-3 py-3 text-center text-sm font-medium text-slate-700">
            Resend available in <span className="tabular-nums">{countdown}</span>
          </p>
        ) : (
          <button disabled={!ready || busy || seconds > 0} className={primaryAction}>
            {busy ? 'Requesting…' : seconds > 0 ? `Try again in ${countdown}` : 'Resend Verification Email'}
          </button>
        )}
        <div role="status" className={error ? 'text-center text-sm text-red-700' : 'sr-only'}>
          {error || (busy ? 'Requesting a verification email.' : '')}
        </div>
      </form>
      <Link href="/login" className={`mt-2 text-sm ${secondaryAction}`}>Back to Login</Link>
    </VerificationCard>
  )
}
