'use client'

import { useRouter } from 'next/navigation'
import { useEffect, useState } from 'react'
import { sessionRequest } from '../services/account-client'

export async function responseMessage(response: Response) {
  if (response.status === 403) return 'Your account does not have permission for this action.'
  if (response.status === 429) return 'Too many requests. Please try again later.'
  const body = await response.json().catch(() => ({}))
  return body.errors?.[0]?.description || body.message || 'Unable to complete this request.'
}

export function useAccountResource<T>(url: string | null) {
  const router = useRouter()
  const [result, setResult] = useState<{ data?: T; error?: string; forbidden?: boolean }>()
  const [version, setVersion] = useState(0)
  const key = `${url}:${version}`
  const [resolved, setResolved] = useState('')
  useEffect(() => {
    if (!url) return
    let current = true
    async function load(path: string) {
      try {
        const response = await sessionRequest(path)
        if (!current) return
        if (response.status === 401) {
          router.replace(`/login?returnTo=${encodeURIComponent(window.location.pathname + window.location.search)}`)
          return
        }
        const value = response.ok ? { data: await response.json() as T }
          : { error: await responseMessage(response), forbidden: response.status === 403 }
        if (!current) return
        setResult(value)
        setResolved(key)
      } catch {
        if (!current) return
        setResult({ error: 'Unable to reach Konaki. Please try again.' })
        setResolved(key)
      }
    }
    void load(url)
    return () => { current = false }
  }, [url, key, router])
  return { ...(resolved === key ? result : undefined), loading: !!url && resolved !== key, reload: () => setVersion(i => i + 1) }
}
