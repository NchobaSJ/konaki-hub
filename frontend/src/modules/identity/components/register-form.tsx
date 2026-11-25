'use client'

import Link from 'next/link'
import { PasswordField, PasswordRequirements } from './auth-fields'
import { useState, type FormEvent } from 'react'
import { useClientReady } from '../hooks/use-client-ready'
import { submitIdentityForm } from '../services/identity-client'
import { button, card, heading, input } from './account-form-styles'
import { ResendVerification } from './resend-verification'

const fields = [
  { name: 'firstName', label: 'First name', type: 'text', autoComplete: 'given-name', max: 100 },
  { name: 'lastName', label: 'Last name', type: 'text', autoComplete: 'family-name', max: 100 },
  { name: 'email', label: 'Email address', type: 'email', autoComplete: 'email', max: 256 },
]

export function RegisterForm({ returnTo }: { returnTo?: string }) {
  const clientReady = useClientReady()
  const [password, setPassword] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [account, setAccount] = useState<{ email: string; sent: boolean } | null>(null)

  async function register(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const values = Object.fromEntries(fields.map(({ name }) => [name, String(form.get(name) ?? '')]))
    values.password = String(form.get('password') ?? '')
    if (values.password !== form.get('confirmPassword')) {
      setError('The passwords must match.')
      return
    }
    setPending(true)
    setError('')
    try {
      const response = await submitIdentityForm('register', values, returnTo)
      const result = await response.json()
      if (!response.ok) {
        setError(result.errors?.[0]?.description ?? result.message ?? 'Check your details and try again.')
        return
      }
      setAccount({ email: result.email, sent: result.emailVerificationSent })
    } catch {
      setError('Unable to complete the request. Please try again.')
    } finally {
      setPending(false)
    }
  }

  return (
    <section className={card}>
      <Link href="/" className="mb-6 inline-block text-3xl font-bold tracking-tight text-[#163e35]">konaki.</Link>
      {account ? (
        <>
          <h1 className={heading}>Check your email</h1>
          <p className="mt-3 break-words text-slate-700">
            {account.sent
              ? <>Open the verification email sent to <strong>{account.email}</strong>, then choose Verify Email Address.</>
              : <>Your account for <strong>{account.email}</strong> was created. Delivery could not be confirmed. Request another link below.</>}
          </p>
          <ResendVerification email={account.email} initialCooldown={account.sent ? 60 : 0} />
        </>
      ) : (
        <>
          <h1 className={heading}>Create your Konaki account</h1>
          <form method="post" action="/api/auth/register" onSubmit={register} className="mt-6 space-y-4">
            {fields.map(field => (
              <label key={field.name} className="block text-sm font-medium">
                {field.label}
                <input className={input} name={field.name} type={field.type} autoComplete={field.autoComplete}
                  required maxLength={field.max} />
              </label>
            ))}
            <PasswordField name="password" label="Password" onValue={setPassword} />
            <PasswordRequirements value={password} />
            <PasswordField name="confirmPassword" label="Confirm password" />
            {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
            <button className={`min-h-12 w-full ${button}`} disabled={!clientReady || pending}>{pending ? 'Creating account…' : 'Create account'}</button>
          </form>
          <p className="mt-4 text-sm">Already have an account? <Link href="/login" className="font-semibold underline">Sign In</Link></p>
          <Link href="/" className="mt-2 inline-flex min-h-11 items-center text-sm text-[#163e35] underline">Continue browsing</Link>
        </>
      )}
    </section>
  )
}
