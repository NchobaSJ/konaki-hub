'use client'

import Link from 'next/link'
import { useRef, useState } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { marketButton } from './market-shell'

export function Participation({ slug, signedIn }: { slug: string; signedIn: boolean }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const returnTo = encodeURIComponent(`/providers/demo/${slug}`)
  const [state, setState] = useState<'guest' | 'unavailable' | 'error'>('guest')
  const [busy, setBusy] = useState(false)

  async function open() {
    if (!signedIn) {
      dialog.current?.showModal()
      return
    }
    setBusy(true)
    try {
      const response = await sessionRequest('/api/auth/me')
      setState(response.ok ? 'unavailable' : response.status === 401 ? 'guest' : 'error')
    } catch {
      setState('error')
    } finally {
      setBusy(false)
      dialog.current?.showModal()
    }
  }

  return <>
    <button type="button" disabled={busy} className={marketButton} onClick={open}>{busy ? 'Checking…' : 'Request Service'}</button>
    <dialog ref={dialog} className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-200 bg-white p-6 text-slate-900 backdrop:bg-slate-900/45" aria-labelledby="participation-title">
      <h2 id="participation-title" className="text-xl font-bold text-[#163e35]">
        {state === 'guest' ? 'Join Konaki to participate' : state === 'error' ? 'Unable to check your account' : 'Service requests are coming later'}
      </h2>
      <p className="mt-3 text-sm leading-relaxed text-slate-700">
        {state === 'guest' ? 'Sign in or create an account. This fictional listing is available to explore while service requests are being prepared.'
          : state === 'error' ? 'Please close this message and try again.' : 'Your account is signed in. This demonstration listing cannot accept a request.'}
      </p>
      <div className="mt-5 flex flex-wrap gap-3">
        {state === 'guest' && <><Link className={marketButton} href={`/login?returnTo=${returnTo}`}>Sign In</Link>
          <Link className="flex min-h-11 items-center underline" href={`/register?returnTo=${returnTo}`}>Create an account</Link></>}
        <button type="button" className="min-h-11 rounded-md px-2 text-sm font-semibold underline" onClick={() => dialog.current?.close()}>Close</button>
      </div>
    </dialog>
  </>
}
