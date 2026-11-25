import { useEffect, useRef, useState } from 'react'
import { captureAccountLink } from '../services/account-link'
import { submitIdentityForm } from '../services/identity-client'

type VerificationLink = { userId: string; token: string }
type VerificationState =
  | { kind: 'checking' | 'invalid' | 'verified' }
  | { kind: 'pending' | 'verifying' | 'retry'; link: VerificationLink }

export function useEmailVerification() {
  const [state, setState] = useState<VerificationState>({ kind: 'checking' })
  const captured = useRef(false)
  const submitting = useRef(false)

  useEffect(() => {
    const frame = window.requestAnimationFrame(() => {
      if (captured.current) return
      captured.current = true
      const link = captureAccountLink()
      setState(link ? { kind: 'pending', link } : { kind: 'invalid' })
    })
    return () => window.cancelAnimationFrame(frame)
  }, [])

  async function verify() {
    if (submitting.current || (state.kind !== 'pending' && state.kind !== 'retry')) return
    submitting.current = true
    const { link } = state
    setState({ kind: 'verifying', link })
    try {
      const response = await submitIdentityForm('verify-email', link)
      if (response.status === 400) {
        setState({ kind: 'invalid' })
        return
      }
      if (response.status === 200) {
        const result: { emailConfirmed?: unknown; status?: unknown } | null = await response.json()
        if (result?.emailConfirmed === true && result.status === 'Active') {
          setState({ kind: 'verified' })
          return
        }
      }
      setState({ kind: 'retry', link })
    } catch {
      setState({ kind: 'retry', link })
    } finally {
      submitting.current = false
    }
  }

  return { state, verify }
}
