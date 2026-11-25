'use client'

import Link from 'next/link'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useClientReady } from '../hooks/use-client-ready'
import { accountRequest } from '../services/account-client'
import { captureAccountLink } from '../services/account-link'
import { button, card, heading, input } from './account-form-styles'
import { PasswordField, PasswordRequirements } from './auth-fields'

const acknowledgement = 'If an eligible account exists, password reset instructions will be sent.'

export function ForgotPasswordForm() {
  const ready = useClientReady()
  const [accepted, setAccepted] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [seconds, setSeconds] = useState(0)
  const deadline = useRef(0)

  useEffect(() => {
    const timer = window.setInterval(() => setSeconds(Math.max(0, Math.ceil((deadline.current - Date.now()) / 1000))), 500)
    return () => window.clearInterval(timer)
  }, [])

  async function requestLink(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || seconds) return
    const email = new FormData(event.currentTarget).get('email')
    setBusy(true)
    setError('')
    try {
      const response = await accountRequest('/api/auth/forgot-password', 'POST', { email })
      if (response.ok || response.status === 429) {
        deadline.current = Date.now() + 60000
        setSeconds(60)
      }
      if (response.ok) setAccepted(true)
      else setError(response.status === 429 ? 'Too many requests. Please try again later.' : 'Check your address and try again.')
    } catch {
      setError('Unable to reach Konaki. Please try again.')
    } finally {
      setBusy(false)
    }
  }

  return <section className={card}>
    <h1 className={heading}>{accepted ? 'Check your inbox' : 'Forgot your password?'}</h1>
    <p className="mt-3 text-sm text-slate-700" role="status">
      {accepted ? acknowledgement : 'Enter the email address you use for Konaki.'}
    </p>
    <form method="post" action="/api/auth/forgot-password" onSubmit={requestLink} className="mt-6 space-y-4">
      <label className="block text-sm font-medium">Email address
        <input name="email" type="email" required maxLength={256} autoComplete="email" className={`min-h-12 ${input}`} />
      </label>
      {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
      <button disabled={!ready || busy || seconds > 0} className={`min-h-12 w-full ${button}`}>
        {busy ? 'Requesting…' : seconds ? `Try again in ${seconds}s` : 'Send Reset Link'}
      </button>
    </form>
    <Link href="/login" className="mt-4 inline-flex min-h-11 items-center text-sm font-semibold text-[#163e35] underline">Back to Login</Link>
  </section>
}

export function ResetPasswordForm() {
  const [link, setLink] = useState<ReturnType<typeof captureAccountLink>>()
  const captured = useRef(false)
  const [password, setPassword] = useState('')
  const [state, setState] = useState<'ready' | 'busy' | 'success'>('ready')
  const [error, setError] = useState('')

  useEffect(() => {
    const timer = window.requestAnimationFrame(() => {
      if (captured.current) return
      captured.current = true
      setLink(captureAccountLink())
    })
    return () => window.cancelAnimationFrame(timer)
  }, [])

  async function reset(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!link || state !== 'ready') return
    const form = new FormData(event.currentTarget)
    if (form.get('newPassword') !== form.get('confirmPassword')) {
      setError('The passwords must match.')
      return
    }
    setError('')
    setState('busy')
    try {
      const response = await accountRequest('/api/auth/reset-password', 'POST', { ...link, newPassword: form.get('newPassword') })
      if (response.ok) {
        setLink(null)
        setState('success')
        return
      }
      const result = await response.json().catch(() => ({}))
      if (result.errors?.some((item: { code: string }) => item.code === 'InvalidToken')) setLink(null)
      setError(response.status === 429 ? 'Too many attempts. Try again later.'
        : result.errors?.[0]?.description ?? result.message ?? 'Unable to reset your password.')
    } catch {
      setError('Unable to reach Konaki. Please try again.')
    }
    setState('ready')
  }

  return <section className={card}>
    <h1 className={heading}>{state === 'success' ? 'Password reset' : 'Reset your password'}</h1>
    {state === 'success' ? <>
      <p role="status" className="mt-3 text-sm text-slate-700">Sign in with your new password.</p>
      <Link href="/login" className={`mt-6 inline-flex min-h-12 w-full items-center justify-center ${button}`}>Continue to Login</Link>
    </> : link === null ? <>
      <p role="alert" className="mt-3 text-sm text-slate-700">This reset link is invalid or has expired.</p>
      <Link href="/forgot-password" className="mt-4 inline-flex min-h-11 items-center font-semibold text-[#163e35] underline">Request a new link</Link>
    </> : !link ? <p role="status" className="mt-3 text-sm text-slate-700">Checking your link…</p>
      : <form method="post" action="/api/auth/reset-password" onSubmit={reset} className="mt-6 space-y-4">
        <PasswordField name="newPassword" label="New password" onValue={setPassword} />
        <PasswordRequirements value={password} />
        <PasswordField name="confirmPassword" label="Confirm new password" />
        {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
        <button disabled={state === 'busy'} className={`min-h-12 w-full ${button}`}>{state === 'busy' ? 'Resetting…' : 'Reset Password'}</button>
      </form>}
  </section>
}
