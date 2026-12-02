import type { ReactNode } from 'react'
import { cookies } from 'next/headers'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { MarketBottomNavigation, MarketFooter, MarketHeader } from '@/modules/marketplace/components/market-shell'

export default async function PublicLayout({ children }: { children: ReactNode }) {
  const signedIn = (await cookies()).has(refreshCookie)
  return <div className="min-h-dvh bg-white pb-[calc(72px+env(safe-area-inset-bottom))] lg:pb-0">
    <MarketHeader signedIn={signedIn} />
    <main>{children}</main>
    <MarketFooter />
    <MarketBottomNavigation />
  </div>
}
