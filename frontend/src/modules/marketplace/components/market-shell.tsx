import Link from 'next/link'
import type { ReactNode } from 'react'
import { MarketIcon } from './market-icons'

export const marketWidth = 'mx-auto w-full max-w-[1300px] px-5 sm:px-8 lg:px-12'
export const marketButton = 'inline-flex min-h-12 items-center justify-center gap-2 rounded-[10px] bg-[#163e35] px-5 py-2.5 text-sm font-semibold text-white hover:bg-[#0f3028] focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-[#163e35]'
const navLink = 'inline-flex min-h-11 items-center rounded-md px-2 text-sm font-semibold text-[#163e35] hover:underline'

export function MarketHeader({ signedIn = false }: { signedIn?: boolean }) {
  return <header className="border-b border-[#dce7e1] bg-white">
    <div className={`flex min-h-[72px] items-center justify-between gap-4 ${marketWidth}`}>
      <Link href="/" className="text-[34px] font-bold leading-none tracking-[-0.07em] text-[#163e35]">konaki<span className="text-[#457661]">.</span></Link>
      <nav aria-label="Marketplace" className="hidden items-center gap-3 lg:flex">
        <Link className={navLink} href="/explore">Explore</Link>
        <Link className={navLink} href="/categories">Categories</Link>
        <span className="px-2 text-sm text-slate-600">Jobs <small className="text-xs text-slate-500">Soon</small></span>
        <span className="px-2 text-sm text-slate-600">Procurement <small className="text-xs text-slate-500">Soon</small></span>
      </nav>
      <div className="hidden items-center gap-4 lg:flex">
        {signedIn ? <Link className={marketButton} href="/dashboard">My Workspace</Link> : <>
          <Link className={navLink} href="/login">Sign In</Link>
          <Link className={marketButton} href="/register">Get Started <MarketIcon name="arrow" className="size-4" /></Link>
        </>}
      </div>
      <details className="relative lg:hidden">
        <summary className="flex min-h-11 cursor-pointer list-none items-center gap-2 rounded-lg border border-[#dce7e1] px-3 text-sm font-semibold text-[#163e35]">
          <MarketIcon name="menu" /> Menu
        </summary>
        <nav aria-label="Mobile marketplace" className="absolute right-0 z-20 mt-2 grid w-52 rounded-xl border border-slate-200 bg-white p-3 shadow-lg">
          <Link href="/explore" className={navLink}>Explore</Link>
          <Link href="/categories" className={navLink}>Categories</Link>
          {signedIn ? <Link href="/dashboard" className={navLink}>My Workspace</Link> : <>
            <Link href="/login" className={navLink}>Sign In</Link><Link href="/register" className={marketButton}>Get Started</Link>
          </>}
          <p className="px-2 pt-2 text-xs text-slate-600">Jobs and Procurement are coming soon.</p>
        </nav>
      </details>
    </div>
  </header>
}

export function MarketFooter() {
  return <footer className="mt-12 bg-[#143a32] text-white">
    <div className={`grid gap-8 py-10 sm:grid-cols-3 ${marketWidth}`}>
      <div><Link href="/" className="text-3xl font-bold">konaki.</Link><p className="mt-2 text-sm text-emerald-100">Discover services across Lesotho.</p></div>
      <nav aria-label="Footer marketplace" className="grid content-start gap-3 text-sm"><Link href="/explore">Explore services</Link><Link href="/categories">Browse categories</Link><Link href="/register">Create an account</Link></nav>
      <div className="space-y-2 text-sm text-emerald-100"><p>Jobs and Procurement are coming soon.</p><p>© {new Date().getFullYear()} Konaki</p></div>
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
