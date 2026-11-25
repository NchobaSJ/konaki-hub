import type { Metadata } from 'next'
import { safeReturnPath } from '@/modules/identity/services/return-path'
import { RegisterForm } from '@/modules/identity/components/register-form'

export const metadata: Metadata = { title: 'Create an account | Konaki' }

export default async function RegisterPage({ searchParams }: { searchParams: Promise<{ returnTo?: string | string[] }> }) {
  const { returnTo } = await searchParams
  const destination = safeReturnPath(typeof returnTo === 'string' ? returnTo : undefined, '')
  return <main className="grid min-h-dvh place-items-center bg-slate-50 px-4 py-10"><RegisterForm returnTo={destination || undefined} /></main>
}
