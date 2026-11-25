import { cookies } from 'next/headers'
import { registrationReturnCookie } from '@/modules/identity/services/session-api'
import Image from 'next/image'
import Link from 'next/link'
import { SignInForm } from '@/modules/identity/components/sign-in-form'
import { safeReturnPath } from '@/modules/identity/services/return-path'

export default async function LoginPage({ searchParams }: { searchParams: Promise<{ returnTo?: string | string[] }> }) {
  const { returnTo } = await searchParams
  const registrationReturn = (await cookies()).get(registrationReturnCookie)?.value
  const destination = safeReturnPath(typeof returnTo === 'string' ? returnTo : registrationReturn)
  return <main className="min-h-dvh bg-white lg:grid lg:grid-cols-2">
    <aside className="relative hidden min-h-dvh overflow-hidden bg-[#163e35] lg:block">
      <Image src="/marketplace/lesotho-trades.webp" alt="" fill sizes="50vw" className="object-cover" priority />
      <div className="absolute inset-x-0 bottom-0 bg-[#163e35] p-10 text-white xl:p-14">
        <p className="text-4xl font-bold tracking-tight">Good work starts locally.</p>
        <p className="mt-3 max-w-md text-emerald-50">Find skilled people and everyday services across Lesotho with Konaki.</p>
      </div>
    </aside>
    <div className="mx-auto grid w-full max-w-md content-center gap-8 px-6 py-12 sm:px-8">
      <Link href="/" className="text-4xl font-bold tracking-tight text-[#163e35]">konaki.</Link>
      <section><SignInForm destination={destination} /></section>
    </div>
  </main>
}
