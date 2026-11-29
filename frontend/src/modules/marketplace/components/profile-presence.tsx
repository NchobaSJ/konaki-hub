'use client'

import { useEffect } from 'react'
import { accountRequest } from '@/modules/identity/services/account-client'

export function ProfilePresence({ providerId }: { providerId: string }) {
  useEffect(() => {
    let last = 0
    function heartbeat() {
      if (document.visibilityState !== 'visible' || Date.now() - last < 5000) return
      last = Date.now()
      void accountRequest(`/api/marketplace/providers/${providerId}/presence`, 'POST').catch(() => {})
    }
    heartbeat()
    const timer = window.setInterval(heartbeat, 25000)
    document.addEventListener('visibilitychange', heartbeat)
    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', heartbeat)
    }
  }, [providerId])
  return null
}
