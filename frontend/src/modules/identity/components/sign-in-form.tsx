'use client'

import Link from 'next/link'
import { useState, type FormEvent } from 'react'
import { useClientReady } from '../hooks/use-client-ready'
import { accountRequest } from '../services/account-client'
import { button, heading, input } from './account-form-styles'
import { PasswordField } from './auth-fields'
import { ResendVerification } from './resend-verification'

export function SignInForm({ destination }: { destination: string }) {
  const ready = useClientReady()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [verifyAddress, setVerifyAddress] = useState<string>()

  async function signIn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending) return
    const form = new FormData(event.currentTarget)
    const email = String(form.get('email'))
    setPending(true)
    setError('')
    setVerifyAddress(undefined)
    try {
      const response = await accountRequest('/api/auth/login', 'POST',
        { email, password: form.get('password'), rememberMe: form.has('rememberMe') })
      if (response.ok) {
        window.location.assign(destination)
        return
      }
      const result = await response.json().catch(() => ({}))
      setError(response.status === 429 ? 'Too many attempts. Please try again later.'
        : result.message ?? 'Check your sign-in details and try again.')
      if (result.code === 'verification_required') setVerifyAddress(email)
    } catch {
      setError('Unable to reach Konaki. Please try again.')
    }
    setPending(false)
  }

  return <>
    <h1 className={heading}>Welcome back</h1>
    <p className="mt-2 text-sm text-slate-600">Sign in to manage your Konaki account.</p>
    <form method="post" action="/api/auth/login" onSubmit={signIn} className="mt-7 space-y-4">
      <label className="block text-sm font-medium">Email address
        <input name="email" className={`min-h-12 ${input}`} type="email" autoComplete="email" maxLength={256} required />
      </label>
      <PasswordField name="password" label="Password" current />
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
        <label className="flex min-h-11 items-center gap-2"><input name="rememberMe" type="checkbox" /> Remember me</label>
        <Link href="/forgot-password" className="font-medium text-[#163e35] underline underline-offset-4">Forgot password?</Link>
      </div>
      {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
      <button disabled={!ready || pending} className={`min-h-12 w-full ${button}`}>{pending ? 'Signing in…' : 'Sign In'}</button>
    </form>
    {verifyAddress && <ResendVerification email={verifyAddress} />}
    <p className="mt-5 text-sm text-slate-700">New to Konaki? <Link href="/register" className="font-semibold underline">Create an account</Link></p>
    <Link href="/" className="mt-3 inline-flex min-h-11 items-center text-sm font-medium text-[#163e35] underline">Continue browsing</Link>
  </>
}
