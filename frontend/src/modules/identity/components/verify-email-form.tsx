'use client'

import Link from 'next/link'
import { useEffect, useRef } from 'react'
import { useEmailVerification } from '../hooks/use-email-verification'
import { primaryAction, VerificationCard, VerificationIcon } from './email-verification/verification-card'
import { VerificationRecovery } from './email-verification/verification-recovery'

export function VerifyEmailForm() {
  const { state, verify } = useEmailVerification()
  const headingRef = useRef<HTMLHeadingElement>(null)

  useEffect(() => {
    if (state.kind === 'invalid' || state.kind === 'verified' || state.kind === 'retry') {
      headingRef.current?.focus()
    }
  }, [state.kind])

  if (state.kind === 'invalid') return <VerificationRecovery headingRef={headingRef} />

  if (state.kind === 'verified') {
    return (
      <VerificationCard headingRef={headingRef} icon="success" title="Email verified!"
        description={<p>Your Konaki account is active. You can now explore Konaki.</p>}>
        <Link href="/login" className={`mt-6 ${primaryAction}`}>Continue to Login</Link>
      </VerificationCard>
    )
  }

  const checking = state.kind === 'checking'
  const verifying = state.kind === 'verifying'
  const retry = state.kind === 'retry'
  return (
    <VerificationCard headingRef={headingRef} icon="mail-check"
      title={retry ? 'Verification interrupted' : 'Verify your email'}
      description={<p>{retry
        ? 'Konaki could not verify your email right now. Try again using the same link.'
        : 'Verify your email address to activate your Konaki account.'}</p>}>
      <button type="button" disabled={checking || verifying} onClick={verify} className={`mt-6 ${primaryAction}`}>
        {(checking || verifying) && (
          <span aria-hidden="true" className="size-4 rounded-full border-2 border-white/50 border-t-white motion-safe:animate-spin" />
        )}
        {checking ? 'Checking link…' : verifying ? 'Verifying email…' : retry ? 'Retry verification' : 'Verify Email'}
      </button>
      <span role="status" className="sr-only">{verifying ? 'Verifying your email address.' : ''}</span>
      <p className="mt-4 flex items-center justify-center gap-2 text-xs text-slate-600">
        <VerificationIcon kind="shield" /> Secure account verification
      </p>
    </VerificationCard>
  )
}
