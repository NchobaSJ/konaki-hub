'use client'

import Image from 'next/image'
import { useEffect, useId, useState, type DragEvent, type FormEvent } from 'react'
import { sessionRequest } from '@/modules/identity/services/account-client'
import { responseMessage, useAccountResource } from '@/modules/identity/hooks/use-account-resource'
import { action, Feedback, field, panel, quiet, WorkspaceTitle } from '@/modules/identity/components/workspace-shell'

type Photo = { id: string; purpose: string; status: string; portfolioPriority?: boolean; providerId?: string }
const names: Record<string, string> = { profile: 'Profile photo or logo', cover: 'Cover photo', portfolio: 'Portfolio photo', job: 'Private job photo' }

function upload(path: string, data: FormData, progress: (percent: number) => void) {
  return new Promise<number>((resolve, reject) => {
    const request = new XMLHttpRequest()
    request.open('POST', path)
    request.timeout = 45000
    request.setRequestHeader('X-Konaki-Action', '1')
    request.upload.onprogress = event => {
      if (event.lengthComputable) progress(Math.round(event.loaded * 100 / event.total))
    }
    request.onload = () => resolve(request.status)
    request.onerror = request.ontimeout = () => reject(new Error('Transfer did not complete'))
    request.send(data)
  })
}

function Thumbnail({ photo, access }: { photo: Photo; access: 'private' | 'review' }) {
  return <a href={`/api/marketplace/photos/${photo.id}/${access}`} target="_blank" rel="noreferrer"
    className="relative block aspect-video overflow-hidden rounded-lg bg-slate-100 focus-visible:outline-2">
    <Image src={`/api/marketplace/photos/${photo.id}/${access}?thumbnail=true`} alt={names[photo.purpose] ?? 'Marketplace photo'}
      fill sizes="(max-width: 640px) 100vw, 260px" className="object-cover" unoptimized />
  </a>
}

export function MarketplacePhotos({ providerId, jobId, editable = true }: { providerId?: string; jobId?: string; editable?: boolean }) {
  const path = providerId ? `/api/marketplace/providers/${providerId}/photos` : `/api/marketplace/jobs/${jobId}/images`
  const photos = useAccountResource<Photo[]>(providerId ? `${path}/manage` : path)
  const uploadId = useId()
  const [file, setFile] = useState<File>()
  const [preview, setPreview] = useState<string>()
  const [purpose, setPurpose] = useState(providerId ? 'profile' : 'job')
  const [progress, setProgress] = useState<number>()
  const [message, setMessage] = useState('')
  useEffect(() => () => { if (preview) URL.revokeObjectURL(preview) }, [preview])

  function pick(selected?: File) {
    setFile(undefined)
    setPreview(undefined)
    if (!selected) return
    if (!['image/jpeg', 'image/png', 'image/webp'].includes(selected.type) || selected.size > 10 * 1024 * 1024) {
      setMessage('Choose a JPEG, PNG or WebP photo up to 10 MB.')
      return
    }
    setMessage('')
    setFile(selected)
    setPreview(URL.createObjectURL(selected))
  }

  function drop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault()
    if (progress === undefined) pick(event.dataTransfer.files[0])
  }

  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!file || progress !== undefined) return
    const form = event.currentTarget
    const data = new FormData()
    data.set('file', file)
    if (providerId) data.set('purpose', purpose)
    setProgress(0)
    setMessage('')
    try {
      let status = await upload(path, data, setProgress)
      if (status === 401 && (await sessionRequest('/api/auth/me')).ok) status = await upload(path, data, setProgress)
      if (status === 201) {
        form.reset()
        pick()
        photos.reload()
      } else {
        setMessage(status === 409 ? 'This photo type has reached its limit. Remove a photo first.'
          : status === 400 ? 'The image could not be decoded or exceeds the supported dimensions.'
          : 'The upload failed. You can retry with the selected file.')
      }
    } catch { setMessage('The upload failed. You can retry with the selected file.') }
    finally { setProgress(undefined) }
  }

  async function remove(id: string) {
    if (!window.confirm('Remove this photo?')) return
    setMessage('')
    try {
      const response = await sessionRequest(`/api/marketplace/photos/${id}`, 'DELETE')
      if (response.ok) photos.reload()
      else setMessage(await responseMessage(response))
    } catch { setMessage('Removal failed. Please try again.') }
  }

  return <section className={`mt-4 ${panel}`}>
    <h3 className="text-lg font-semibold text-[#163e35]">{providerId ? 'Profile and portfolio photos' : 'Private job photos'}</h3>
    <p className="mb-4 mt-2 text-sm text-slate-600">{providerId
      ? 'Approved photos become visible when your profile is published.'
      : 'These photos are private by default. You can share them with matching providers from the job’s contact preferences. Keep identifying details out of the image.'}</p>
    {editable && <form className="space-y-4" method="post" encType="multipart/form-data" onSubmit={send}>
      {providerId && <label className="block text-sm font-semibold">Photo type<select className={field} value={purpose} onChange={event => setPurpose(event.target.value)}>
        {['profile','cover','portfolio'].map(value => <option key={value} value={value}>{names[value]}</option>)}</select></label>}
      <div className="rounded-xl border-2 border-dashed border-slate-300 p-4" onDragOver={event => event.preventDefault()} onDrop={drop}>
        <label htmlFor={uploadId} className="font-semibold">Choose or drop a photo</label>
        <input id={uploadId} className={field} type="file" accept="image/jpeg,image/png,image/webp"
          onChange={event => pick(event.target.files?.[0])} disabled={progress !== undefined} />
        <p className="mt-2 text-sm text-slate-600">JPEG, PNG or WebP up to 10 MB.</p>
      </div>
      {preview && <div className="relative aspect-video max-w-xs overflow-hidden rounded-lg bg-slate-100">
        <Image src={preview} alt="Selected photo preview" fill sizes="300px" className="object-contain" unoptimized />
      </div>}
      {progress !== undefined && <p role="status" className="text-sm">Uploading and processing · {progress}%</p>}
      <button className={action} disabled={!file || progress !== undefined}>{progress === undefined ? 'Upload photo' : 'Uploading…'}</button>
    </form>}
    <Feedback text={message || photos.error || (photos.loading ? 'Loading photos…' : '')} error={!!(message || photos.error)} />
    {!!photos.data?.length && <ul className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{photos.data.map(photo => <li className="min-w-0" key={photo.id}>
      <Thumbnail photo={photo} access="private" /><p className="my-2 text-sm">{names[photo.purpose]} · {photo.status}</p>
      {providerId && photo.purpose === 'portfolio' && photo.status === 'Approved' &&
        <button type="button" aria-pressed={!!photo.portfolioPriority} className={quiet} onClick={async () => {
          try {
            const result = await sessionRequest(`/api/marketplace/photos/${photo.id}/portfolio-priority`, 'PUT', { prioritised: !photo.portfolioPriority })
            if (result.ok) photos.reload()
            else setMessage(await responseMessage(result))
          } catch { setMessage('Unable to update photo priority.') }
        }}>{photo.portfolioPriority ? 'Remove public priority' : 'Prioritise on public profile'}</button>}
      <button type="button" onClick={() => void remove(photo.id)} className={quiet}>Remove photo</button>
    </li>)}</ul>}
  </section>
}

export function MarketplacePhotoReview({ providerId }: { providerId?: string }) {
  const queue = useAccountResource<Photo[]>(providerId
    ? `/api/marketplace/providers/${providerId}/photos/review` : '/api/marketplace/photos/review-queue')
  const [error, setError] = useState('')
  const [working, setWorking] = useState<string>()
  async function decide(id: string, decision: string) {
    setWorking(id)
    setError('')
    try {
      const response = await sessionRequest(`/api/marketplace/photos/${id}/${decision}`, 'POST')
      if (response.ok) queue.reload()
      else setError(await responseMessage(response))
    } catch { setError('Unable to record the decision.') }
    finally { setWorking(undefined) }
  }
  return <>
    {providerId ? <h3 className="mb-3 text-lg font-semibold text-[#163e35]">Provider photos</h3>
      : <WorkspaceTitle title="Marketplace photo review" intro="Review provider imagery before it can appear publicly." />}
    <Feedback text={error || queue.error || (queue.loading ? 'Loading review queue…' : '')} error={!!(error || queue.error)} />
    {queue.data?.length === 0 && <p>{providerId ? 'This provider has no photos.' : 'No provider photos are waiting for review.'}</p>}
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">{queue.data?.map(photo => <article className={panel} key={photo.id}>
      <Thumbnail photo={photo} access="review" /><p className="my-3 text-sm">{names[photo.purpose]} · {photo.status === 'PendingReview' ? 'Pending review' : photo.status}</p>
      {photo.status === 'PendingReview' && <div className="flex flex-wrap gap-2">
        <button className={action} disabled={!!working} onClick={() => void decide(photo.id, 'approve')}>Approve</button>
        <button className={quiet} disabled={!!working} onClick={() => void decide(photo.id, 'reject')}>Reject</button>
      </div>}
    </article>)}</div>
  </>
}
