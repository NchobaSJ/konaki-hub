'use client'

import Image from 'next/image'
import { useState } from 'react'
import { toDataURL } from 'qrcode'
import { marketButton } from './market-shell'

export function ProfileShare({ slug, name }: { slug: string; name: string }) {
  const [share, setShare] = useState<{ url: string; png: string }>()
  const [feedback, setFeedback] = useState('')

  async function prepare() {
    try {
      const origin = process.env.NODE_ENV === 'production' && process.env.NEXT_PUBLIC_APP_URL
        ? process.env.NEXT_PUBLIC_APP_URL : window.location.origin
      const url = new URL(`/marketplace/providers/${slug}`, origin).toString()
      const png = await toDataURL(url, { width: 280, margin: 4, errorCorrectionLevel: 'M' })
      setShare({ url, png })
    } catch {
      setFeedback('Unable to create the profile QR code.')
    }
  }

  return <section className="my-4 space-y-3">
    <button className={marketButton} onClick={() => void prepare()}>Share profile</button>
    {share && <div className="grid gap-4 rounded-xl border p-4 sm:grid-cols-[176px_1fr]">
      <Image src={share.png} alt={`QR code for ${name}`} width={176} height={176} unoptimized />
      <div className="min-w-0 space-y-2">
        <p className="font-semibold">{name}</p>
        <input className="w-full rounded border p-2" aria-label="Public profile URL" value={share.url} readOnly onFocus={event => event.currentTarget.select()} />
        <div className="flex flex-wrap gap-2">
          <button className={marketButton} onClick={() => {
            if (!navigator.clipboard) { setFeedback('Select and copy the profile URL above.'); return }
            void navigator.clipboard.writeText(share.url).then(() => setFeedback('Link copied.'), () => setFeedback('Select and copy the profile URL above.'))
          }}>Copy link</button>
          {typeof navigator !== 'undefined' && typeof navigator.share === 'function' &&
            <button className={marketButton} onClick={() => void navigator.share({ title: name, url: share.url }).catch(() => undefined)}>Share</button>}
          <a className={marketButton} href={`https://wa.me/?text=${encodeURIComponent(share.url)}`} target="_blank" rel="noopener noreferrer">Share on WhatsApp</a>
          <a className={marketButton} href={share.png} download="konaki-profile.png">Download QR code</a>
        </div>
      </div>
    </div>}
    {feedback && <p role="status">{feedback}</p>}
  </section>
}
