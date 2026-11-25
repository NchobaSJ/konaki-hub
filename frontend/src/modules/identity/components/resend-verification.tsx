'use client'

import { useState, type FormEvent } from 'react'
import { useClientReady } from '../hooks/use-client-ready'
import { resendAcknowledgement, useVerificationResend } from '../hooks/use-verification-resend'
import { button, input } from './account-form-styles'

export function ResendVerification({
  email: registeredEmail,
  initialCooldown = 0,
}: {
  email?: string
  initialCooldown?: number
}) {
  const clientReady = useClientReady()
  const [email, setEmail] = useState(registeredEmail ?? '')
  const [acknowledged, setAcknowledged] = useState(false)
  const { seconds, busy, error, resend } = useVerificationResend(initialCooldown)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setAcknowledged(await resend(email))
  }

  return (
    <form method="post" action="/api/auth/resend-verification" onSubmit={handleSubmit} className="mt-6 space-y-3 border-t border-slate-200 pt-6">
      {!registeredEmail && (
        <label className="block text-sm font-medium">
          Email address
          <input className={input} type="email" autoComplete="email" maxLength={256} required
            value={email} onChange={event => setEmail(event.target.value)} />
        </label>
      )}
      <button className={button} disabled={!clientReady || busy || seconds > 0}>
        {busy ? 'Requesting…' : seconds ? `Resend in ${seconds}s` : 'Resend verification email'}
      </button>
      {(error || acknowledged) && <p role="status" className="text-sm text-slate-700">{error || resendAcknowledgement}</p>}
    </form>
  )
}
