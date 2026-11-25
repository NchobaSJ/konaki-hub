import type { ReactNode, Ref } from 'react'

type Icon = 'mail' | 'mail-check' | 'success' | 'alert' | 'shield'

export function VerificationIcon({ kind }: { kind: Icon }) {
  const paths = {
    mail: <><rect x="3" y="5" width="18" height="14" rx="2" /><path d="m3 7 9 6 9-6" /></>,
    'mail-check': <><path d="M12 19H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v5M3 7l9 6 9-6m-5 10 2 2 4-4" /></>,
    success: <><circle cx="12" cy="12" r="9" /><path d="m8 12 2.5 2.5L16 9" /></>,
    alert: <><path d="M12 22s7-3 7-10V5l-7-3-7 3v7c0 7 7 10 7 10Z" /><path d="M12 8v4m0 4h.01" /></>,
    shield: <><path d="M12 22s7-3 7-10V5l-7-3-7 3v7c0 7 7 10 7 10Z" /><path d="m9 12 2 2 4-4" /></>,
  }
  return (
    <svg aria-hidden="true" width={kind === 'shield' ? 16 : 30} height={kind === 'shield' ? 16 : 30}
      viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round">{paths[kind]}</svg>
  )
}

const focus = 'focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-[#163e35]'
export const primaryAction = `inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-lg bg-[#163e35] px-4 py-3 text-sm font-semibold text-white hover:bg-[#0f3028] disabled:cursor-wait disabled:opacity-75 motion-safe:transition-colors ${focus}`
export const secondaryAction = `inline-flex min-h-11 items-center justify-center rounded-md px-2 font-medium text-[#163e35] underline underline-offset-4 ${focus}`
export const recoveryInput = `min-h-12 w-full rounded-lg border border-slate-400 px-3 text-base text-gray-900 placeholder:text-slate-500 ${focus}`

export function VerificationCard({
  icon, title, description, children, headingRef,
}: {
  icon: Exclude<Icon, 'shield'>
  title: string
  description: ReactNode
  children?: ReactNode
  headingRef: Ref<HTMLHeadingElement>
}) {
  const tone = {
    mail: 'bg-[#e5eeeb] text-[#163e35]',
    'mail-check': 'bg-[#e5eeeb] text-[#163e35]',
    success: 'bg-green-100 text-green-700',
    alert: 'bg-red-100 text-red-700',
  }
  return (
    <section aria-labelledby="verification-title"
      className="w-full rounded-[20px] border border-slate-200 bg-white px-6 py-8 text-center shadow-[0_8px_28px_rgba(15,23,42,0.06)] sm:px-9 sm:py-9">
      <div className="text-[32px] leading-none font-bold tracking-tight text-[#163e35]">konaki.</div>
      <p className="mt-1.5 text-xs text-slate-600">Connect. Discover. Grow.</p>
      <div className={`mx-auto mt-8 grid size-[66px] place-items-center rounded-full ${tone[icon]}`}>
        <VerificationIcon kind={icon} />
      </div>
      <h1 id="verification-title" ref={headingRef} tabIndex={-1}
        className="mt-4 text-2xl leading-tight font-bold tracking-tight text-gray-900 focus:outline-none sm:text-[30px]">
        {title}
      </h1>
      <div className="mt-3 text-sm leading-relaxed text-slate-600 sm:text-[15px]">{description}</div>
      {children}
    </section>
  )
}
