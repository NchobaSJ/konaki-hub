import Link from 'next/link'

export function BrandLogo({ inverse = false, className = '' }: { inverse?: boolean; className?: string }) {
  return <Link href="/" aria-label="KonakiHub home" className={`inline-flex w-fit shrink-0 items-center gap-2 rounded-lg focus-visible:outline-2 focus-visible:outline-offset-4 ${className}`}>
    <span aria-hidden="true" className={`relative grid size-8 shrink-0 place-items-center rounded-[11px] text-lg leading-none font-black ${inverse ? 'bg-emerald-100 text-[#163e35]' : 'bg-[#163e35] text-white'}`}>
      K
      <span className={`absolute right-1 bottom-1 size-1 rounded-full ${inverse ? 'bg-[#30694f]' : 'bg-[#a8e6ad]'}`} />
    </span>
    <span className={`whitespace-nowrap text-2xl leading-none font-extrabold tracking-[-0.065em] ${inverse ? 'text-white' : 'text-[#163e35]'}`}>
      konaki<span className={inverse ? 'text-emerald-200' : 'text-[#30694f]'}>hub</span>
    </span>
  </Link>
}
