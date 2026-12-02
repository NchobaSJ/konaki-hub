'use client'

import Link from 'next/link'
import { usePathname, useRouter } from 'next/navigation'
import { createContext, useContext, useRef, useState, type ReactNode } from 'react'
import { BrandLogo } from '@/components/shared/brand-logo'
import { NotificationBell } from '@/modules/marketplace/components/notification-bell'
import { sessionRequest } from '../services/account-client'
import { responseMessage, useAccountResource } from '../hooks/use-account-resource'
import type { Profile, WorkspaceSelection } from '../types/account'

const ProfileContext = createContext<{
  user: Profile
  reload: () => void
  reloadWorkspaces: () => void
  currentWorkspace: WorkspaceSelection['currentWorkspace'] | undefined
  workspacesLoading: boolean
  switchingWorkspace: boolean
  switchWorkspace: (id: string, destination?: string) => Promise<void>
} | null>(null)
export function useWorkspaceProfile() {
  const profile = useContext(ProfileContext)
  if (!profile) throw new Error('The account workspace is unavailable')
  return profile
}

const links: [string, string, string?][] = [
  ['/admin/users', 'Users', 'identity.users.read'],
  ['/admin/marketplace/verification', 'Provider verification', 'marketplace.verification.review'],
  ['/admin/marketplace/photos', 'Photo review', 'marketplace.media.review'],
  ['/admin/marketplace', 'Provider review', 'marketplace.providers.review'],
  ['/admin/marketplace/jobs', 'Job post management', 'marketplace.jobs.moderate'],
  ['/admin/roles', 'Roles', 'identity.roles.read'],
  ['/admin/permissions', 'Permissions', 'identity.permissions.read'],
  ['/admin/security-events', 'Security events', 'identity.audit.read'],
]
const shared = [['/marketplace/requests', 'Direct requests'], ['/marketplace/bookings', 'Bookings']]
const personal = [['/dashboard', 'Overview'], ['/account/profile', 'Personal profile'],
  ['/account/security', 'Password & security'], ['/account/sessions', 'Active sessions'],
  ['/marketplace/my-jobs', 'Marketplace jobs'], ...shared, ['/marketplace/provider', 'Provider profile']]
const providerLinks = [['/marketplace/provider', 'Provider profile'], ['/marketplace/jobs', 'Job board'], ...shared,
  ['/marketplace/calendar', 'Provider calendar'], ['/marketplace/billing', 'Subscriptions'], ['/marketplace/alerts', 'Job alerts']]
export const panel = 'rounded-2xl border border-slate-200 bg-white p-5 sm:p-7'
export const action = 'inline-flex min-h-11 items-center justify-center rounded-lg bg-[#163e35] px-4 py-2 text-sm font-semibold text-white hover:bg-[#0f3028] disabled:opacity-60 focus-visible:outline-2 focus-visible:outline-offset-2'
export const quiet = 'inline-flex min-h-11 items-center justify-center rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold text-[#163e35] hover:bg-slate-100 focus-visible:outline-2'
export const field = 'mt-1 min-h-11 w-full rounded-lg border border-slate-400 bg-white px-3 py-2 text-base text-slate-900 focus-visible:outline-2 focus-visible:outline-[#163e35]'

export function WorkspaceTitle({ title, intro }: { title: string; intro?: string }) {
  return <header className="mb-6">
    <h1 className="text-3xl font-bold tracking-tight text-[#163e35] sm:text-4xl">{title}</h1>
    {intro && <p className="mt-2 text-sm leading-relaxed text-slate-600">{intro}</p>}
  </header>
}
export function Feedback({ text, error = false }: { text?: string; error?: boolean }) {
  return text ? <p role={error ? 'alert' : 'status'} className={`text-sm ${error ? 'text-red-800' : 'text-slate-700'}`}>{text}</p> : null
}

export function WorkspaceShell({ children }: { children: ReactNode }) {
  const profile = useAccountResource<Profile>('/api/auth/me')
  const workspaces = useAccountResource<WorkspaceSelection>('/api/me/workspaces')
  const [switching, setSwitching] = useState(false)
  const [collapsed, setCollapsed] = useState(false)
  const [error, setError] = useState('')
  const dialog = useRef<HTMLDialogElement>(null)
  const workspaceDialog = useRef<HTMLDialogElement>(null)
  const pathname = usePathname()
  const router = useRouter()
  const admin = pathname.startsWith('/admin')
  const user = profile.data
  const choices = workspaces.data?.workspaces ?? []
  const hasAdmin = user?.permissions.some(key => links.some(item => item[2] === key))
  const providerMode = workspaces.data?.currentWorkspace.id === 'provider'
  const menu = admin ? links.filter(([href, , permission]) => user?.permissions.includes(permission!)
    && (href !== '/admin/marketplace/photos' || !user.permissions.includes('marketplace.providers.review')))
    : providerMode ? providerLinks : personal
  const hasProvider = choices.some(item => item.id === 'provider')

  async function switchWorkspace(id: string, destination?: string) {
    setSwitching(true)
    setError('')
    try {
      const response = await sessionRequest('/api/me/workspaces/switch', 'POST', { workspaceId: id })
      if (!response.ok) { setError(await responseMessage(response)); return }
      workspaceDialog.current?.close()
      workspaces.reload()
      const target = destination ?? (id === 'administration' ? '/admin' : id === 'provider' ? '/marketplace/provider' : '/dashboard')
      if (target !== pathname) router.push(target)
    } catch {
      setError('Unable to switch workspaces. Try again.')
    } finally { setSwitching(false) }
  }

  async function logout() {
    try {
      const response = await sessionRequest('/api/auth/logout', 'POST')
      if (response.ok || response.status === 401) {
        router.replace('/')
        router.refresh()
      }
      else setError(await responseMessage(response))
    } catch { setError('Unable to sign out. Try again.') }
  }

  const workspaceChoices = <>
    <p className="px-3 pb-2 text-xs font-semibold text-slate-600">Available workspaces</p>
    {choices.map(item => <button key={item.id} disabled={switching} type="button" onClick={() => switchWorkspace(item.id)}
      className="block min-h-11 w-full rounded-md px-3 text-left text-sm text-[#163e35] hover:bg-emerald-50 focus-visible:outline-2">
      {workspaces.data?.currentWorkspace.id === item.id ? '✓ ' : ''}{item.id === 'personal' ? 'Customer / Personal' : item.name}
    </button>)}
  </>

  const navigation = <nav aria-label={admin ? 'Administration' : providerMode ? 'Provider workspace' : 'Customer workspace'} className="grid gap-1">
    {menu.map(([href, label]) => <Link key={href} onClick={() => dialog.current?.close()} href={href}
      aria-current={pathname === href ? 'page' : undefined}
      className={`flex min-h-11 items-center rounded-lg px-3 text-sm font-semibold ${pathname === href ? 'bg-[#e6f1eb] text-[#163e35]' : 'text-slate-700 hover:bg-slate-100'}`}>{label}</Link>)}
    <Link href="/explore" className="flex min-h-11 items-center px-3 text-sm text-slate-700 hover:underline">Explore services</Link>
  </nav>

  return <div className="min-h-dvh bg-[#f5f8f6] text-slate-900">
    <header className="sticky top-0 z-40 border-b border-slate-200 bg-white">
      <div className="mx-auto grid min-h-[72px] max-w-[1440px] grid-cols-[1fr_auto] items-center gap-x-3 gap-y-1 px-4 py-2 sm:px-8 lg:grid-cols-[1fr_auto_auto]">
        <BrandLogo className="col-start-1 row-start-1" />
        {user && <div className="col-span-2 row-start-2 flex flex-wrap items-center gap-1 sm:gap-2 lg:col-span-1 lg:col-start-2 lg:row-start-1">
          <details className="relative hidden sm:block"><summary className={`cursor-pointer list-none ${quiet}`}>
            {workspaces.data?.currentWorkspace.name ?? (workspaces.loading ? 'Loading workspaces…' : 'Workspaces')} ▾
          </summary><div className="absolute right-0 z-20 mt-2 w-64 rounded-xl border border-slate-200 bg-white p-2 shadow-lg">{workspaceChoices}</div></details>
          <button type="button" className={`sm:hidden ${quiet}`} onClick={() => workspaceDialog.current?.showModal()}>Workspaces</button>
          {hasProvider && !admin && <button type="button" className={quiet} disabled={switching}
            onClick={() => void switchWorkspace(providerMode ? 'personal' : 'provider')}>{providerMode ? 'Switch to customer' : 'Switch to provider'}</button>}
          <button type="button" className={quiet} onClick={logout}>Sign out</button>
        </div>}
        <div className="col-start-2 row-start-1 justify-self-end lg:col-start-3"><NotificationBell signedIn /></div>
      </div>
    </header>
    {(error || (user && workspaces.error)) && <div className="mx-auto max-w-[1440px] px-4 pt-3 sm:px-8"><Feedback text={error || workspaces.error} error /></div>}
    {profile.loading ? <main className="mx-auto max-w-[1440px] p-6"><Feedback text="Loading your account…" /></main>
      : profile.error || !user ? <main className="mx-auto max-w-[1440px] p-6"><Feedback text={profile.error} error />
        <button className={`mt-4 ${quiet}`} onClick={profile.reload}>Retry</button></main>
        : admin && !hasAdmin ? <main className="mx-auto max-w-[1440px] p-6"><WorkspaceTitle title="Administration is unavailable" />
          <p className="mb-4 text-sm">Your account does not have access to this workspace.</p><Link href="/dashboard" className={action}>Back to personal workspace</Link></main>
          : <ProfileContext.Provider value={{
            user, reload: profile.reload, reloadWorkspaces: workspaces.reload,
            currentWorkspace: workspaces.data?.currentWorkspace, workspacesLoading: workspaces.loading,
            switchingWorkspace: switching, switchWorkspace,
          }}>
            <div className="mx-auto flex max-w-[1440px] gap-6 px-4 py-5 sm:px-8">
              <aside className={`hidden shrink-0 self-start rounded-xl border border-slate-200 bg-white p-3 lg:block ${collapsed ? 'w-auto' : 'w-56'}`}>
                <button type="button" className={quiet} aria-expanded={!collapsed} onClick={() => setCollapsed(!collapsed)}>{collapsed ? 'Show navigation' : 'Hide navigation'}</button>
                {!collapsed && <div className="mt-3">{navigation}</div>}
              </aside>
              <main className="min-w-0 flex-1">
                <div className="mb-4 flex flex-wrap items-center gap-3 text-xs text-slate-600">
                  <button type="button" className={`lg:hidden ${quiet}`} onClick={() => dialog.current?.showModal()}>Menu</button>
                  <span>{admin ? 'Platform Administration' : providerMode ? 'Provider Workspace' : 'Customer Workspace'}</span>
                  {admin && pathname !== '/admin' && <span aria-hidden="true">/ {menu.find(([route]) => route === pathname)?.[1]}</span>}
                </div>
                {children}
              </main>
            </div>
          </ProfileContext.Provider>}
    <dialog ref={dialog} aria-label="Workspace navigation" className="fixed inset-y-0 left-0 m-0 h-full max-h-none w-64 max-w-[90vw] bg-white p-4 backdrop:bg-slate-900/45">
      <button type="button" className={`mb-4 ${quiet}`} onClick={() => dialog.current?.close()}>Close menu</button>{navigation}
    </dialog>
    <dialog ref={workspaceDialog} aria-labelledby="workspace-title" className="fixed inset-x-0 bottom-0 top-auto m-0 max-h-[85dvh] w-full max-w-none overflow-y-auto rounded-t-3xl bg-white p-5 backdrop:bg-slate-900/45">
      <div className="mb-4 flex items-center justify-between"><h2 id="workspace-title" className="text-lg font-bold">Switch workspace</h2>
        <button type="button" className={quiet} onClick={() => workspaceDialog.current?.close()}>Close</button></div>
      {workspaceChoices}<Feedback text={error} error />
    </dialog>
  </div>
}
