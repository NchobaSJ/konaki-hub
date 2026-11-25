import type { ReactNode } from 'react'
import { cookies } from 'next/headers'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { MarketFooter, MarketHeader } from '@/modules/marketplace/components/market-shell'

export default async function PublicLayout({ children }: { children: ReactNode }) {
  const signedIn = (await cookies()).has(refreshCookie)
  return <div className="min-h-dvh bg-white"><MarketHeader signedIn={signedIn} /><main>{children}</main><MarketFooter /></div>
}
