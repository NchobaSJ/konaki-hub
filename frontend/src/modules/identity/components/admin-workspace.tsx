'use client'

import Link from 'next/link'
import { useState, type FormEvent } from 'react'
import { sessionRequest } from '../services/account-client'
import { responseMessage, useAccountResource } from '../hooks/use-account-resource'
import type { AdminUser, AuditEvent, Page, Permission, Role } from '../types/account'
import { action, Feedback, field, panel, quiet, useWorkspaceProfile, WorkspaceTitle } from './workspace-shell'

const pages = [
  ['/admin/marketplace/verification', 'Provider verification', 'Review private provider evidence.', 'marketplace.verification.review'],
  ['/admin/marketplace/photos', 'Photo review', 'Review provider images before publication.', 'marketplace.media.review'],
  ['/admin/marketplace', 'Provider review', 'Review marketplace profiles before publication.', 'marketplace.providers.review'],
  ['/admin/marketplace/jobs', 'Job post management', 'Find and remove posted marketplace jobs.', 'marketplace.jobs.moderate'],
  ['/admin/users', 'Users', 'Review accounts and manage authorised access.', 'identity.users.read'],
  ['/admin/roles', 'Roles', 'Create or manage custom roles and their permissions.', 'identity.roles.read'],
  ['/admin/permissions', 'Permissions', 'Read the implemented Identity permission catalogue.', 'identity.permissions.read'],
  ['/admin/security-events', 'Security events', 'Review account and administrative audit events.', 'identity.audit.read'],
]
const pageSize = 20

export function AdminOverview() {
  const { user } = useWorkspaceProfile()
  return <>
    <WorkspaceTitle title="Platform administration" intro="Manage Konaki accounts and access." />
    <div className="grid gap-4 sm:grid-cols-2">{pages.filter(([url, , , key]) => user.permissions.includes(key)
      && (url !== '/admin/marketplace/photos' || !user.permissions.includes('marketplace.providers.review'))).map(([url, name, description]) =>
      <Link className={`${panel} block hover:border-[#8aaf9c]`} href={url} key={url}>
        <h2 className="text-lg font-bold text-[#163e35]">{name}</h2><p className="mt-2 text-sm text-slate-600">{description}</p>
      </Link>)}</div>
  </>
}

function Pagination({ page, total, change }: { page: number; total: number; change: (page: number) => void }) {
  return <div className="flex flex-wrap items-center justify-end gap-2">
    <button className={quiet} disabled={page <= 1} onClick={() => change(page - 1)}>Previous</button>
    <span className="p-2 text-sm">Page {page} of {Math.max(1, Math.ceil(total / pageSize))}</span>
    <button className={quiet} disabled={page * pageSize >= total} onClick={() => change(page + 1)}>Next</button>
  </div>
}

function useAdminMutation() {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  async function run(url: string, method: string, body?: unknown) {
    if (busy) return false
    setError(''); setBusy(true)
    try {
      const response = await sessionRequest(url, method, body)
      if (response.ok) return true
      setError(await responseMessage(response))
    } catch { setError('Unable to update this resource. Please try again.') }
    finally { setBusy(false) }
    return false
  }
  return { error, busy, run }
}

export function AdminUsers() {
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<string>()
  const { user: actor } = useWorkspaceProfile()
  const canDelete = actor.roles.includes('SuperAdmin') && actor.permissions.includes('identity.users.status.manage')
  const [marked, setMarked] = useState<AdminUser[]>([])
  const [reviewing, setReviewing] = useState(false)
  const mutation = useAdminMutation()
  const confirmation = `DELETE ${marked.length}`

  async function deleteMarked(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const value = new FormData(event.currentTarget).get('confirmation')
    if (await mutation.run('/api/admin/users/bulk-delete', 'POST', { ids: marked.map(user => user.id), confirmation: value })) {
      setMarked([])
      setReviewing(false)
      setSelected(undefined)
      setPage(1)
      results.reload()
    }
  }

  const results = useAccountResource<Page<AdminUser>>(`/api/admin/users?page=${page}&${query}`)
  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const values = new URLSearchParams()
    for (const [key, value] of new FormData(event.currentTarget)) if (typeof value === 'string' && value) values.set(key, value)
    setPage(1); setQuery(values.toString()); setSelected(undefined)
  }

  return <>
    <WorkspaceTitle title="Users" intro="Search accounts, review verification status and manage authorised access." />
    <form onSubmit={filter} className={`mb-5 grid items-end gap-3 sm:grid-cols-2 xl:grid-cols-4 ${panel}`}>
      <label className="text-sm font-semibold">Search<input className={field} name="search" maxLength={200} placeholder="Name or email" /></label>
      <label className="text-sm font-semibold">Account status<select name="status" className={field}><option value="">All statuses</option>
        {['PendingVerification','Active','Suspended','Disabled'].map(state => <option key={state}>{state}</option>)}</select></label>
      <label className="text-sm font-semibold">Email verification<select name="emailConfirmed" className={field}>
        <option value="">All accounts</option><option value="true">Verified</option><option value="false">Unverified</option></select></label>
      <button className={action}>Apply filters</button>
    </form>
    {canDelete && marked.length > 0 && <section className={`mb-4 ${panel}`}>
      <div className="flex flex-wrap items-center gap-3">
        <p role="status" className="font-semibold">{marked.length} marked for deletion</p>
        <button type="button" className={quiet} disabled={mutation.busy} onClick={() => setReviewing(value => !value)}>
          {reviewing ? 'Close review' : 'Review marked accounts'}
        </button>
        <button type="button" className={quiet} disabled={mutation.busy} onClick={() => { setMarked([]); setReviewing(false) }}>Clear marks</button>
      </div>
      {reviewing && <form method="post" key={confirmation} onSubmit={deleteMarked} className="mt-4 space-y-3">
        <p>Deleting these accounts permanently removes their files and related records, including shared quotations and bookings.</p>
        <ul className="max-h-48 list-disc space-y-1 overflow-auto pl-5">{marked.map(user => <li className="break-all" key={user.id}>{user.email}</li>)}</ul>
        <label className="block max-w-xs font-semibold">Type {confirmation} to confirm
          <input className={field} name="confirmation" required autoComplete="off" />
        </label>
        <button className="min-h-11 rounded-lg bg-red-800 px-3 py-2 font-semibold text-white" disabled={mutation.busy}>Permanently delete marked accounts</button>
        <Feedback text={mutation.error} error />
      </form>}
    </section>}
    <Feedback text={results.loading ? 'Loading accounts…' : results.error} error={!!results.error} />
    <div className="space-y-3">
      {results.data?.items.map(user => <article key={user.id} className={panel}>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="min-w-0"><h2 className="font-bold text-[#163e35]">{user.firstName} {user.lastName}</h2>
            <p className="break-all text-sm">{user.email}</p>
            <p className="mt-1 text-xs text-slate-600">{user.status} · {user.emailConfirmed ? 'Email verified' : 'Email unverified'} · {user.roles.join(', ') || 'No explicit roles'}</p>
          </div>
          {canDelete && actor.id !== user.id && <label className="flex min-h-11 items-center gap-2 text-sm">
            <input type="checkbox" aria-label={`Mark ${user.email} for deletion`} checked={marked.some(item => item.id === user.id)}
              disabled={mutation.busy || (marked.length >= 50 && !marked.some(item => item.id === user.id))}
              onChange={event => {
                const checked = event.currentTarget.checked
                setMarked(current => checked ? [...current, user] : current.filter(item => item.id !== user.id))
                setReviewing(false)
              }} /> Mark for deletion
          </label>}
          <button className={quiet} aria-expanded={selected === user.id} onClick={() => setSelected(selected === user.id ? undefined : user.id)}>
            {selected === user.id ? 'Close details' : 'View details'}
          </button>
        </div>
        {selected === user.id && <AdminUserDetails key={user.id} target={user} changed={results.reload} />}
      </article>)}
      {results.data && !results.data.total && <p className={panel}>No accounts match the current filters.</p>}
      {results.data && <Pagination page={page} total={results.data.total} change={value => { setPage(value); setSelected(undefined) }} />}
    </div>
  </>
}

function AdminUserDetails({ target, changed }: { target: AdminUser; changed: () => void }) {
  const { user } = useWorkspaceProfile()
  const can = (key: string) => user.permissions.includes(key) && target.id !== user.id
  const memberships = useAccountResource<Role[]>(user.permissions.includes('identity.users.roles.read') ? `/api/admin/users/${target.id}/roles` : null)
  const roles = useAccountResource<Role[]>(can('identity.users.roles.assign') && user.permissions.includes('identity.roles.read') ? '/api/admin/roles' : null)
  const available = roles.data?.filter(role => role.name !== 'User' && !memberships.data?.some(item => item.id === role.id))
  const mutation = useAdminMutation()
  async function deleteAccount(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const email = new FormData(event.currentTarget).get('confirmation')
    if (await mutation.run(`/api/admin/users/${target.id}`, 'DELETE', { email })) changed()
  }
  async function status(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (await mutation.run(`/api/admin/users/${target.id}/status`, 'PATCH', { status: new FormData(event.currentTarget).get('status') })) changed()
  }
  async function assign(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (await mutation.run(`/api/admin/users/${target.id}/roles`, 'POST', { roleId: new FormData(event.currentTarget).get('roleId') })) {
      memberships.reload(); changed()
    }
  }
  async function unassign(role: Role) {
    if (!window.confirm(`Remove the ${role.name} role from this account?`)) return
    if (await mutation.run(`/api/admin/users/${target.id}/roles/${role.id}`, 'DELETE')) { memberships.reload(); changed() }
  }

  return <div className="mt-4 grid gap-4 border-t border-slate-200 pt-4">
    <p className="text-sm text-slate-600">Created {new Date(target.createdAt).toLocaleDateString()} · {target.lastLoginAt ? `Last sign-in ${new Date(target.lastLoginAt).toLocaleString()}` : 'No recorded sign-in'}</p>
    {can('identity.users.status.manage') && <form onSubmit={status} className="flex flex-wrap items-end gap-2">
      <label className="min-w-40 text-sm font-semibold">Change status<select className={field} name="status"
        defaultValue={['Active','Suspended','Disabled'].includes(target.status) ? target.status : 'Suspended'}>
        {['Active','Suspended','Disabled'].map(state => <option key={state} disabled={state === 'Active' && !target.emailConfirmed}>{state}</option>)}</select></label>
      <button className={quiet} disabled={mutation.busy}>Update status</button>
    </form>}
    {memberships.data && <ul className="flex flex-wrap items-center gap-2 text-sm">{memberships.data.map(role => <li key={role.id}
      className="flex flex-wrap items-center gap-1 rounded-lg bg-slate-100 px-2 py-1">
      {role.name}{role.name !== 'User' && can('identity.users.roles.revoke') &&
        <button className="min-h-11 px-2 underline" onClick={() => unassign(role)} disabled={mutation.busy} aria-label={`Remove ${role.name}`}>Remove</button>}
    </li>)}</ul>}
    {!!available?.length && <form onSubmit={assign} className="flex flex-wrap items-end gap-2">
      <label className="min-w-40 text-sm font-semibold">Role<select className={field} name="roleId" required>
        {available.map(role => <option value={role.id} key={role.id}>{role.name}</option>)}</select></label>
      <button disabled={mutation.busy} className={action}>Assign role</button>
    </form>}
    {can('identity.users.status.manage') && user.roles.includes('SuperAdmin') && <details className="rounded-lg border border-red-300 p-3">
      <summary className="cursor-pointer font-semibold text-red-800">Delete user permanently</summary>
      <form method="post" onSubmit={deleteAccount} className="mt-3 space-y-3">
        <p className="text-sm">This deletes the account, uploaded files, and related marketplace records, including bookings and quotations involving other users. This cannot be undone.</p>
        <label className="block text-sm font-semibold">Type {target.email} to confirm
          <input name="confirmation" type="email" className={field} required autoComplete="off" />
        </label>
        <button className="min-h-11 rounded-lg bg-red-800 px-3 py-2 font-semibold text-white" disabled={mutation.busy}>Permanently delete user</button>
      </form>
    </details>}
    <Feedback text={mutation.error || memberships.error} error />
  </div>
}

export function AdminRoles() {
  const { user } = useWorkspaceProfile()
  const roles = useAccountResource<Role[]>('/api/admin/roles')
  const mutation = useAdminMutation()
  const [selected, setSelected] = useState<string>()
  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = event.currentTarget
    const data = new FormData(form)
    if (await mutation.run('/api/admin/roles', 'POST', { name: data.get('name'), description: data.get('description') })) {
      form.reset(); roles.reload()
    }
  }
  return <>
    <WorkspaceTitle title="Roles" intro="View system roles and manage eligible custom roles." />
    {user.permissions.includes('identity.roles.create') && <form className={`mb-5 grid items-end gap-3 sm:grid-cols-[1fr_1.5fr_auto] ${panel}`} onSubmit={create}>
      <label className="text-sm font-semibold">New role name<input className={field} name="name" maxLength={70} required /></label>
      <label className="text-sm font-semibold">Description<input className={field} name="description" maxLength={250} /></label>
      <button disabled={mutation.busy} className={action}>Create role</button><Feedback text={mutation.error} error />
    </form>}
    <Feedback text={roles.loading ? 'Loading roles…' : roles.error} error={!!roles.error} />
    <div className="space-y-3">{roles.data?.map(role => <article className={panel} key={role.id}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div><h2 className="font-bold text-[#163e35]">{role.name}</h2>
          <p className="text-xs text-slate-600">{role.builtIn ? 'Built-in role' : 'Custom role'}{role.description && ` · ${role.description}`}</p></div>
        <button className={quiet} aria-expanded={selected === role.id} onClick={() => setSelected(selected === role.id ? undefined : role.id)}>
          {selected === role.id ? 'Close details' : 'View role'}
        </button>
      </div>
      {selected === role.id && <AdminRoleDetails role={role} changed={roles.reload} />}
    </article>)}</div>
  </>
}

function AdminRoleDetails({ role, changed }: { role: Role; changed: () => void }) {
  const { user } = useWorkspaceProfile()
  const permissions = useAccountResource<string[]>(user.permissions.includes('identity.permissions.read') ? `/api/admin/roles/${role.id}/permissions` : null)
  const catalogue = useAccountResource<Permission[]>(!role.builtIn && user.permissions.includes('identity.roles.permissions.manage')
    ? '/api/admin/permissions' : null)
  const mutation = useAdminMutation()
  async function update(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    if (await mutation.run(`/api/admin/roles/${role.id}`, 'PATCH', { name: data.get('name'), description: data.get('description') })) changed()
  }
  async function updatePermissions(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const keys = new FormData(event.currentTarget).getAll('keys')
    if (await mutation.run(`/api/admin/roles/${role.id}/permissions`, 'PUT', { keys })) permissions.reload()
  }
  async function remove() {
    if (window.confirm(`Delete the custom role ${role.name}?`) && await mutation.run(`/api/admin/roles/${role.id}`, 'DELETE')) changed()
  }
  return <div className="mt-4 grid gap-4 border-t border-slate-200 pt-4">
    {!role.builtIn && user.permissions.includes('identity.roles.update') && <form onSubmit={update} className="grid items-end gap-3 sm:grid-cols-[1fr_1.5fr_auto]">
      <label className="text-sm font-semibold">Role name<input className={field} name="name" maxLength={70} required defaultValue={role.name} /></label>
      <label className="text-sm font-semibold">Description<input className={field} name="description" maxLength={250} defaultValue={role.description ?? ''} /></label>
      <button disabled={mutation.busy} className={quiet}>Save role</button>
    </form>}
    {catalogue.data && permissions.data && !role.builtIn ? <form onSubmit={updatePermissions} className="grid gap-3">
      <fieldset><legend className="font-semibold">Role permissions</legend>
        <div className="grid gap-1 md:grid-cols-2">{catalogue.data.filter(item => !item.key.endsWith('.self') && user.permissions.includes(item.key)).map(item =>
          <label key={item.key} className="flex min-h-11 items-center gap-2 break-all text-sm"><input type="checkbox" name="keys"
            value={item.key} defaultChecked={permissions.data?.includes(item.key)} />{item.name}</label>)}</div>
      </fieldset><button disabled={mutation.busy} className={`justify-self-start ${action}`}>Save permissions</button>
    </form> : permissions.data && <ul className="flex flex-wrap gap-2 text-xs">{permissions.data.map(key =>
      <li key={key} className="break-all rounded-md bg-slate-100 p-2">{key}</li>)}</ul>}
    {!role.builtIn && user.permissions.includes('identity.roles.delete') && <button type="button" disabled={mutation.busy} onClick={remove}
      className={`justify-self-start text-red-800 ${quiet}`}>Delete custom role</button>}
    <Feedback text={mutation.error || permissions.error || catalogue.error} error />
  </div>
}

export function AdminPermissions() {
  const [search, setSearch] = useState('')
  const catalogue = useAccountResource<Permission[]>('/api/admin/permissions')
  return <>
    <WorkspaceTitle title="Permissions" intro="The catalogue contains the capabilities enforced by the Identity API." />
    <div className={panel}>
      <label className="block max-w-md text-sm font-semibold">Search permissions<input className={field} maxLength={100}
        value={search} onChange={event => setSearch(event.target.value)} placeholder="e.g. sessions" /></label>
      <Feedback text={catalogue.loading ? 'Loading permissions…' : catalogue.error} error={!!catalogue.error} />
      <h2 className="mb-3 mt-5 font-bold text-[#163e35]">Identity</h2>
      <dl className="divide-y divide-slate-200">{catalogue.data?.filter(item =>
        `${item.key} ${item.description}`.toLowerCase().includes(search.trim().toLowerCase())).map(item => <div key={item.key} className="py-3">
        <dt className="break-all text-sm font-semibold">{item.key}</dt>
        <dd className="mt-1 text-sm text-slate-600">{item.description}</dd>
        <dd className="mt-1 text-xs text-slate-600">Roles · {item.roles.join(', ') || 'No assigned roles'}</dd>
      </div>)}</dl>
    </div>
  </>
}

export function AdminEvents() {
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  const events = useAccountResource<Page<AuditEvent>>(`/api/admin/security-events?page=${page}&${query}`)
  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const values = new URLSearchParams()
    for (const [key, value] of new FormData(event.currentTarget)) if (typeof value === 'string' && value.trim()) values.set(key, value.trim())
    setQuery(values.toString()); setPage(1)
  }
  return <>
    <WorkspaceTitle title="Security events" intro="Inspect safe authentication and administration audit records." />
    <form onSubmit={filter} className={`mb-5 grid items-end gap-3 sm:grid-cols-2 xl:grid-cols-4 ${panel}`}>
      <label className="text-sm font-semibold">Event type<input name="eventType" className={field} maxLength={80} /></label>
      <label className="text-sm font-semibold">User ID<input name="userId" className={field} maxLength={36} /></label>
      <label className="text-sm font-semibold">Outcome<select name="outcome" className={field}>
        <option value="">All outcomes</option><option>succeeded</option><option>rejected</option><option>revoked</option>
      </select></label><button className={action}>Apply filters</button>
    </form>
    <Feedback text={events.loading ? 'Loading events…' : events.error} error={!!events.error} />
    <div className="space-y-3">{events.data?.items.map(item => <article key={item.id} className={panel}>
      <h2 className="font-bold text-[#163e35]">{item.eventType.replaceAll('_',' ')} · {item.outcome}</h2>
      <p className="text-sm text-slate-600">{new Date(item.createdAt).toLocaleString()}</p>
      {item.userId && <p className="break-all text-xs text-slate-600">User ID · {item.userId}</p>}
      {item.sessionId && <p className="break-all text-xs text-slate-600">Session ID · {item.sessionId}</p>}
      {item.targetId && <p className="break-all text-xs text-slate-600">Target ID · {item.targetId}</p>}
    </article>)}
      {events.data && !events.data.total && <p className={panel}>No events match these filters.</p>}
      {events.data && <Pagination page={page} total={events.data.total} change={setPage} />}
    </div>
  </>
}
