'use client'

import { useState, type FormEvent, type ReactNode } from 'react'
import { action, Feedback, field, panel, quiet, useWorkspaceProfile, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'
import { useAccountResource, responseMessage } from '@/modules/identity/hooks/use-account-resource'
import { sessionRequest } from '@/modules/identity/services/account-client'
import type { Page } from '@/modules/identity/types/account'
import { categories } from '../data/demo-providers'
import { MarketplacePhotoReview } from './marketplace-photos'
import { ProviderDirectoryAdmin } from './provider-directory-admin'
import { ReviewPagination } from './review-pagination'

type ProfileRow = { id: string; name: string; district: string; status: string; category: string; pendingPhotos: number }
type ProfileDetails = Omit<ProfileRow, 'pendingPhotos'> & { headline: string; type: string; description: string; businessPhone?: string; businessEmail?: string; serviceAreas: string[] }
type JobRow = { id: string; title: string; description: string; category: string; district: string; status: string; deadline: string }
const categoryName = (key: string) => categories.find(([value]) => value === key)?.[1] ?? key
const statuses: Record<string, string> = { PendingReview: 'Pending review', ChangesRequested: 'Changes requested' }

function ReviewFilters({ submit, searchLabel, children }: { submit: (data: FormData) => void; searchLabel: string; children?: ReactNode }) {
  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    submit(new FormData(event.currentTarget))
  }
  return <form onSubmit={search} className={`${panel} mb-4 flex flex-wrap items-end gap-3`}>
    <label className="min-w-40 flex-1 text-sm font-semibold">{searchLabel}
      <input className={field} type="search" name="search" maxLength={160} />
    </label>
    <label className="text-sm font-semibold">Category<select name="category" className={field}>
      <option value="">All categories</option>
      {categories.map(([key, label]) => <option value={key} key={key}>{label}</option>)}
    </select></label>
    {children}
    <button className={action}>Search</button>
  </form>
}

export function ProviderReview() {
  const { user } = useWorkspaceProfile()
  const canReviewPhotos = user.permissions.includes('marketplace.media.review')
  const [page, setPage] = useState(1)
  const [filter, setFilter] = useState('')
  const [selected, setSelected] = useState<string>()
  const [showDirectory, setShowDirectory] = useState(false)
  const queue = useAccountResource<Page<ProfileRow>>(`/api/marketplace/providers/reviews?page=${page}&${filter}`)

  function closeProfile(reviewed = false) {
    setSelected(undefined)
    if (reviewed && page > 1 && queue.data?.items.length === 1) setPage(page - 1)
    else queue.reload()
  }

  return <>
    <WorkspaceTitle title="Provider review" intro="Review submitted profiles and their photos before publication." />
    <ReviewFilters searchLabel="Search providers" submit={data => {
      setFilter(new URLSearchParams({ search: String(data.get('search')).trim(), category: String(data.get('category')), filter: String(data.get('filter')) }).toString())
      setSelected(undefined)
      setPage(1)
    }}>
      <label className="text-sm font-semibold">Show<select name="filter" className={field}>
        <option value="profiles">Profiles awaiting review</option>
        {canReviewPhotos && <option value="photos">Providers with photos awaiting review</option>}
        <option value="all">All provider profiles</option>
      </select></label>
    </ReviewFilters>
    <Feedback text={queue.error || (queue.loading ? 'Loading providers…' : '')} error={!!queue.error} />
    {queue.data?.items.length === 0 && <p className="text-sm text-slate-600">No providers on this page match your filters.</p>}
    <ul className="divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white">
      {queue.data?.items.map(provider => <li key={provider.id}>
        <button type="button" aria-expanded={selected === provider.id} onClick={() => {
          if (selected === provider.id) closeProfile()
          else setSelected(provider.id)
        }} className="flex w-full flex-wrap items-start justify-between gap-2 px-4 py-3 text-left hover:bg-emerald-50 focus-visible:outline-2 focus-visible:-outline-offset-2">
          <span className="min-w-0 break-words">
            <strong className="block text-[#163e35]">{provider.name}</strong>
            <span className="text-sm text-slate-600">{provider.district} · {categoryName(provider.category)}</span>
          </span>
          <span className="text-sm text-slate-700">{statuses[provider.status] ?? provider.status}
            {provider.pendingPhotos > 0 && <span className="block">{provider.pendingPhotos} {provider.pendingPhotos === 1 ? 'photo' : 'photos'} awaiting review</span>}
          </span>
        </button>
        {selected === provider.id && <ProviderReviewDetails id={provider.id} canReviewPhotos={canReviewPhotos} onDecision={() => closeProfile(true)} />}
      </li>)}
    </ul>
    {queue.data && <ReviewPagination page={page} total={queue.data.total} onPage={value => { setSelected(undefined); setPage(value) }} />}
    {user.roles.includes('SuperAdmin') && <div className="mt-6">
      <button type="button" className={quiet} aria-expanded={showDirectory} onClick={() => setShowDirectory(value => !value)}>
        {showDirectory ? 'Hide provider account tools' : 'Show provider account tools'}
      </button>
      {showDirectory && <ProviderDirectoryAdmin />}
    </div>}
  </>
}

function ProviderReviewDetails({ id, canReviewPhotos, onDecision }: { id: string; canReviewPhotos: boolean; onDecision: () => void }) {
  const profile = useAccountResource<ProfileDetails>(`/api/marketplace/providers/${id}/review`)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function decide(decision: 'publish' | 'request-changes') {
    setBusy(true); setError('')
    try {
      const response = await sessionRequest(`/api/marketplace/providers/${id}/${decision}`, 'POST')
      if (response.ok) onDecision()
      else setError(await responseMessage(response))
    } catch { setError('Unable to save the review. Please try again.') }
    finally { setBusy(false) }
  }
  const provider = profile.data
  return <div className="space-y-4 border-t border-slate-200 bg-slate-50 p-4 sm:p-6">
    <Feedback text={profile.error || (profile.loading ? 'Loading profile…' : '')} error={!!profile.error} />
    {provider && <>
      <h3 className="text-lg font-semibold text-[#163e35]">{provider.headline}</h3>
      <p className="whitespace-pre-wrap break-words text-sm">{provider.description}</p>
      <p className="text-sm text-slate-700">{provider.type} · {[provider.district, ...provider.serviceAreas].join(', ')}</p>
      <div className="flex flex-wrap gap-3 break-all text-sm">
        {provider.businessPhone && <a className="underline" href={`tel:${provider.businessPhone}`}>{provider.businessPhone}</a>}
        {provider.businessEmail && <a className="underline" href={`mailto:${encodeURIComponent(provider.businessEmail)}`}>{provider.businessEmail}</a>}
      </div>
      {canReviewPhotos && <MarketplacePhotoReview providerId={id} />}
      <Feedback text={error} error />
      {provider.status === 'PendingReview' && <div className="flex flex-wrap gap-2">
        <button type="button" className={action} disabled={busy} onClick={() => void decide('publish')}>Publish profile</button>
        <button type="button" className={quiet} disabled={busy} onClick={() => void decide('request-changes')}>Request changes</button>
      </div>}
    </>}
  </div>
}

export function JobModeration() {
  const [page, setPage] = useState(1)
  const [filter, setFilter] = useState('')
  const [selected, setSelected] = useState<string>()
  const [removing, setRemoving] = useState(false)
  const [error, setError] = useState('')
  const jobs = useAccountResource<Page<JobRow>>(`/api/marketplace/admin/jobs?page=${page}&${filter}`)
  async function remove(job: JobRow) {
    if (!window.confirm(`Permanently remove “${job.title}”? This deletes its quotations and any linked booking. The customer and bidders will be notified.`)) return
    setRemoving(true); setError('')
    try {
      const response = await sessionRequest(`/api/marketplace/admin/jobs/${job.id}`, 'DELETE')
      if (!response.ok) { setError(await responseMessage(response)); return }
      setSelected(undefined)
      if (page > 1 && jobs.data?.items.length === 1) setPage(page - 1)
      else jobs.reload()
    } catch { setError('Unable to remove the job. Please try again.') }
    finally { setRemoving(false) }
  }
  return <>
    <WorkspaceTitle title="Job post management" intro="Search posted marketplace jobs and remove content that violates Konaki’s rules." />
    <ReviewFilters searchLabel="Search job titles and descriptions" submit={data => {
      setFilter(new URLSearchParams({ search: String(data.get('search')).trim(), category: String(data.get('category')) }).toString())
      setSelected(undefined)
      setError('')
      setPage(1)
    }} />
    <Feedback text={jobs.error || (jobs.loading ? 'Loading posted jobs…' : '')} error={!!jobs.error} />
    {jobs.data?.items.length === 0 && <p className="text-sm text-slate-600">No posted jobs on this page match your filters.</p>}
    <ul className="divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white">
      {jobs.data?.items.map(job => <li key={job.id}>
        <button type="button" aria-expanded={selected === job.id} onClick={() => {
          setError('')
          setSelected(current => current === job.id ? undefined : job.id)
        }} className="flex w-full flex-wrap items-start justify-between gap-2 px-4 py-3 text-left hover:bg-emerald-50 focus-visible:outline-2 focus-visible:-outline-offset-2">
          <span className="min-w-0 break-words">
            <strong className="block text-[#163e35]">{job.title}</strong>
            <span className="text-sm text-slate-600">{categoryName(job.category)} · {job.district}</span>
          </span>
          <span className="text-sm text-slate-700">{job.status}</span>
        </button>
        {selected === job.id && <div className="space-y-3 border-t border-slate-200 bg-slate-50 p-4">
          <p className="whitespace-pre-wrap break-words text-sm">{job.description}</p>
          <p className="text-sm text-slate-600">Quotation deadline {new Date(job.deadline).toLocaleString('en-LS')}</p>
          <Feedback text={error} error />
          <button type="button" disabled={removing} className={`${quiet} text-red-800`} onClick={() => void remove(job)}>
            {removing ? 'Removing…' : 'Remove job permanently'}
          </button>
        </div>}
      </li>)}
    </ul>
    {jobs.data && <ReviewPagination page={page} total={jobs.data.total} onPage={value => { setSelected(undefined); setPage(value) }} />}
  </>
}
