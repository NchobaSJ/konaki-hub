import Link from 'next/link'
import type { ReactNode } from 'react'
import { BrandLogo } from '@/components/shared/brand-logo'
import { MarketIcon } from './market-icons'
import { NotificationBell } from './notification-bell'

export const marketWidth = 'mx-auto w-full max-w-[1300px] px-5 sm:px-8 lg:px-12'
export const marketButton = 'inline-flex min-h-12 items-center justify-center gap-2 rounded-[10px] bg-[#163e35] px-5 py-2.5 text-sm font-semibold text-white hover:bg-[#0f3028] focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-[#163e35]'
const navLink = 'inline-flex min-h-11 items-center rounded-md px-2 text-sm font-semibold text-[#163e35] hover:underline'
const marketplaceLinks = [
  { href: '/explore', label: 'Explore', icon: 'search' },
  { href: '/categories', label: 'Categories', icon: 'filter' },
  { href: '/pricing', label: 'Pricing', icon: 'bag' },
  { href: '/marketplace/jobs', label: 'Job board', icon: 'briefcase' },
]
const bottomItem = 'flex min-h-[71px] min-w-0 flex-col items-center justify-center gap-1 rounded-md text-center text-[11px] leading-none sm:text-xs'

export function MarketHeader({ signedIn = false }: { signedIn?: boolean }) {
  return <header className="sticky top-0 z-40 border-b border-[#dce7e1] bg-white">
    <div className="mx-auto flex min-h-[72px] w-full max-w-[1300px] items-center gap-2 px-4 sm:px-8 xl:px-12">
      <BrandLogo className="mr-auto lg:mr-0" />
      <nav aria-label="Marketplace" className="mx-auto hidden items-center gap-1 lg:flex xl:gap-3">
        {marketplaceLinks.map(({ href, label }) => <Link key={href} className={navLink} href={href}>{label}</Link>)}
        <span className="px-2 text-sm text-slate-600">Procurement <small className="text-xs text-slate-500">Soon</small></span>
      </nav>
      <div className="hidden shrink-0 items-center gap-2 lg:flex xl:gap-4">
        {signedIn ? <Link className={marketButton} href="/dashboard">My Workspace</Link> : <>
          <Link className={navLink} href="/login">Sign In</Link>
          <Link className={marketButton} href="/register">Get Started <MarketIcon name="arrow" className="size-4" /></Link>
        </>}
      </div>
      <details className="relative lg:hidden">
        <summary aria-label="Account menu" className="flex min-h-11 min-w-11 cursor-pointer list-none items-center justify-center gap-2 rounded-lg border border-[#dce7e1] px-2 text-sm font-semibold text-[#163e35] [&::-webkit-details-marker]:hidden">
          <MarketIcon name="menu" /> <span className="hidden sm:inline">Account</span>
        </summary>
        <nav aria-label="Account" className="absolute right-0 z-20 mt-2 grid w-52 rounded-xl border border-slate-200 bg-white p-3 shadow-lg">
          {signedIn ? <Link href="/dashboard" className={navLink}>My Workspace</Link> : <>
            <Link href="/login" className={navLink}>Sign In</Link><Link href="/register" className={marketButton}>Get Started</Link>
          </>}
        </nav>
      </details>
      <NotificationBell key={String(signedIn)} signedIn={signedIn} />
    </div>
  </header>
}

export function MarketBottomNavigation() {
  return <nav aria-label="Marketplace" className="fixed inset-x-0 bottom-0 z-30 border-t border-[#dce7e1] bg-white pb-[env(safe-area-inset-bottom)] lg:hidden">
    <div className="mx-auto grid max-w-xl grid-cols-5">
      {marketplaceLinks.map(({ href, label, icon }) => <Link key={href} href={href}
        className={`${bottomItem} font-semibold text-[#163e35] hover:bg-emerald-50 focus-visible:outline-2 focus-visible:-outline-offset-2`}>
        <MarketIcon name={icon} />
        <span>{label}</span>
      </Link>)}
      <span className={`${bottomItem} text-slate-600`}>
        <MarketIcon name="tool" className="size-4" />
        <span>Procurement</span>
        <small className="text-[10px]">Soon</small>
      </span>
    </div>
  </nav>
}

export function MarketFooter() {
  return <footer className="mt-12 bg-[#143a32] text-white">
    <div className={`grid gap-8 py-10 sm:grid-cols-3 ${marketWidth}`}>
      <div><BrandLogo inverse /><p className="mt-2 text-sm text-emerald-100">Discover services across Lesotho.</p></div>
      <nav aria-label="Footer marketplace" className="grid content-start gap-3 text-sm"><Link href="/explore">Explore services</Link><Link href="/categories">Browse categories</Link><Link href="/register">Create an account</Link></nav>
      <div className="space-y-2 text-sm text-emerald-100"><p>Procurement is coming soon.</p><p>© {new Date().getFullYear()} KonakiHub</p></div>
    </div>
  </footer>
}
export function MarketSection({ title, children, action }: { title: string; children: ReactNode; action?: ReactNode }) {
  return <section className={`py-8 sm:py-10 ${marketWidth}`}>
    <div className="mb-5 flex flex-wrap items-end justify-between gap-3">
      <h2 className="text-[27px] font-bold leading-tight tracking-tight text-[#163e35] sm:text-[32px]">{title}</h2>{action}
    </div>
    {children}
  </section>
}
