import { useEffect, useRef, useState } from 'react'
import { submitIdentityForm } from '../services/identity-client'

export const resendAcknowledgement = 'If an eligible account exists, a verification email will be sent.'

export function useVerificationResend(initialCooldown = 0) {
  const [seconds, setSeconds] = useState(initialCooldown)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const deadline = useRef(0)
  const inFlight = useRef(false)

  useEffect(() => {
    if (initialCooldown) deadline.current = Date.now() + initialCooldown * 1000
    const timer = window.setInterval(() => {
      setSeconds(Math.max(0, Math.ceil((deadline.current - Date.now()) / 1000)))
    }, 500)
    return () => window.clearInterval(timer)
  }, [initialCooldown])

  async function resend(email: string) {
    if (inFlight.current || seconds > 0) return false
    inFlight.current = true
    setBusy(true)
    setError('')
    try {
      const response = await submitIdentityForm('resend-verification', { email })
      if (response.ok || response.status === 429) {
        deadline.current = Date.now() + 60000
        setSeconds(60)
      }
      if (response.ok) return true
      setError(response.status === 429
        ? 'Too many requests. Please try again later.'
        : response.status === 400
          ? 'Check the email address and try again.'
          : 'Unable to reach Konaki. Please try again.')
      return false
    } catch {
      setError('Unable to reach Konaki. Please try again.')
      return false
    } finally {
      inFlight.current = false
      setBusy(false)
    }
  }

  return { seconds, busy, error, resend }
}
