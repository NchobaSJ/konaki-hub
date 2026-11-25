'use client'

import Link from 'next/link'
import { useRouter } from 'next/navigation'
import { useRef, useState, type FormEvent } from 'react'
import { sessionRequest } from '../services/account-client'
import { responseMessage, useAccountResource } from '../hooks/use-account-resource'
import type { DeviceSession } from '../types/account'
import { PasswordField, PasswordRequirements } from './auth-fields'
import { action, Feedback, field, panel, quiet, useWorkspaceProfile, WorkspaceTitle } from './workspace-shell'

export function Dashboard() {
  const { user } = useWorkspaceProfile()
  return <>
    <WorkspaceTitle title={`Welcome, ${user.firstName}`} intro="Manage your account and explore services across Lesotho." />
    <section className={`mb-5 grid gap-4 sm:grid-cols-2 ${panel}`}>
      <div><h2 className="text-xl font-bold text-[#163e35]">Your account</h2><p className="mt-2 break-all text-sm">{user.email}</p>
        <p className="mt-1 text-sm text-slate-600">{user.emailConfirmed ? 'Email verified' : 'Email verification pending'} · {user.status}</p></div>
      <div className="flex flex-wrap items-center gap-2 sm:justify-end">
        <Link className={quiet} href="/account/profile">Edit profile</Link><Link className={action} href="/explore">Explore services</Link>
      </div>
    </section>
    <div className="grid gap-3 sm:grid-cols-2">
      {['Service requests', 'Saved providers', 'Bookings', 'Job applications'].map(label => <section key={label} className={panel}>
        <h2 className="font-bold text-[#163e35]">{label}</h2><p className="mt-2 text-sm text-slate-600">Coming in a future Konaki release.</p>
      </section>)}
    </div>
  </>
}

export function PersonalProfile() {
  const { user, reload } = useWorkspaceProfile()
  const [busy, setBusy] = useState(false)
  const [feedback, setFeedback] = useState<{ text: string; error?: boolean }>()
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    setBusy(true); setFeedback(undefined)
    try {
      const response = await sessionRequest('/api/auth/me', 'PATCH', {
        firstName: data.get('firstName'), lastName: data.get('lastName'), phoneNumber: data.get('phoneNumber') || null,
      })
      if (!response.ok) setFeedback({ text: await responseMessage(response), error: true })
      else { setFeedback({ text: 'Profile saved.' }); reload() }
    } catch { setFeedback({ text: 'Unable to save your profile.', error: true }) }
    finally { setBusy(false) }
  }
  return <>
    <WorkspaceTitle title="Your profile" intro="Update the personal details attached to your Konaki account." />
    <form onSubmit={save} className={`max-w-2xl space-y-4 ${panel}`}>
      <div className="grid gap-4 sm:grid-cols-2">
        <label className="block text-sm font-semibold">First name<input className={field} name="firstName" required maxLength={100} defaultValue={user.firstName} /></label>
        <label className="block text-sm font-semibold">Last name<input className={field} name="lastName" required maxLength={100} defaultValue={user.lastName} /></label>
      </div>
      <label className="block text-sm font-semibold">Email address<input className={field} type="email" readOnly value={user.email} /></label>
      <label className="block text-sm font-semibold">Phone number<input className={field} name="phoneNumber" type="tel" pattern="\+[1-9][0-9]{6,14}" placeholder="+26650000000" defaultValue={user.phoneNumber ?? ''} /></label>
      <Feedback text={feedback?.text} error={feedback?.error} /><button disabled={busy} className={action}>{busy ? 'Saving…' : 'Save profile'}</button>
    </form>
  </>
}

export function AccountSecurity() {
  const router = useRouter()
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function change(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    if (form.get('newPassword') !== form.get('confirmPassword')) { setError('The passwords must match.'); return }
    setBusy(true); setError('')
    try {
      const response = await sessionRequest('/api/auth/change-password', 'POST', {
        currentPassword: form.get('currentPassword'), newPassword: form.get('newPassword'),
      })
      if (response.ok) { router.replace('/login'); router.refresh(); return }
      setError(await responseMessage(response))
    } catch { setError('Unable to update your password.') }
    finally { setBusy(false) }
  }
  return <>
    <WorkspaceTitle title="Password and security" intro="Changing your password signs out all existing devices." />
    <form onSubmit={change} className={`max-w-2xl space-y-4 ${panel}`}>
      <PasswordField name="currentPassword" label="Current password" current />
      <PasswordField name="newPassword" label="New password" onValue={setPassword} /><PasswordRequirements value={password} />
      <PasswordField name="confirmPassword" label="Confirm new password" />
      <Feedback text={error} error /><button disabled={busy} className={action}>{busy ? 'Updating…' : 'Change password'}</button>
    </form>
    <Link href="/account/sessions" className={`mt-5 ${quiet}`}>Manage active sessions</Link>
  </>
}

export function AccountSessions() {
  const router = useRouter()
  const sessions = useAccountResource<DeviceSession[]>('/api/auth/sessions')
  const confirmation = useRef<HTMLDialogElement>(null)
  const [selected, setSelected] = useState<DeviceSession | 'all'>('all')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  function confirm(session: typeof selected) { setSelected(session); setError(''); confirmation.current?.showModal() }
  async function revoke() {
    setBusy(true)
    try {
      const response = selected === 'all' ? await sessionRequest('/api/auth/logout-all', 'POST')
        : selected.isCurrent ? await sessionRequest('/api/auth/logout', 'POST')
          : await sessionRequest(`/api/auth/sessions/${selected.id}`, 'DELETE')
      if (!response.ok) { setError(await responseMessage(response)); return }
      if (selected === 'all' || selected.isCurrent) { router.replace('/login'); router.refresh(); return }
      confirmation.current?.close(); sessions.reload()
    } catch { setError('Unable to sign out that session.') }
    finally { setBusy(false) }
  }
  return <>
    <WorkspaceTitle title="Active sessions" intro="Review the devices that are signed in to your account." />
    <Feedback text={sessions.loading ? 'Loading sessions…' : sessions.error} error={!!sessions.error} />
    <div className="space-y-3">
      {sessions.data?.map(session => <article key={session.id} className={`flex flex-wrap items-center justify-between gap-3 ${panel}`}>
        <div><h2 className="font-bold text-[#163e35]">{session.deviceName}{session.isCurrent && ' · Current device'}</h2>
          <p className="mt-1 text-sm text-slate-600">Last activity {new Date(session.lastUsedAt).toLocaleString()}</p></div>
        <button className={quiet} onClick={() => confirm(session)}>Sign out device</button>
      </article>)}
    </div>
    {!!sessions.data?.length && <button className={`mt-5 ${quiet}`} onClick={() => confirm('all')}>Sign out of all devices</button>}
    <dialog ref={confirmation} aria-labelledby="revoke-title" className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl bg-white p-6 backdrop:bg-slate-900/45">
      <h2 id="revoke-title" className="text-xl font-bold text-[#163e35]">{selected === 'all' ? 'Sign out of all devices?' : 'Sign out this device?'}</h2>
      <p className="my-3 text-sm">The affected devices will need to sign in again.</p><Feedback text={error} error />
      <div className="mt-4 flex flex-wrap gap-2"><button className={quiet} onClick={() => confirmation.current?.close()}>Cancel</button>
        <button className={action} onClick={revoke} disabled={busy}>{busy ? 'Signing out…' : 'Confirm sign out'}</button></div>
    </dialog>
  </>
}
