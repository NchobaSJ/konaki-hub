import type { Metadata } from 'next'
import { VerifyEmailForm } from '@/modules/identity/components/verify-email-form'

export const metadata: Metadata = { title: 'Verify your email | Konaki', referrer: 'no-referrer' }

export default function VerifyEmailPage() {
  return (
    <main className="grid min-h-dvh place-items-center bg-[#f8fafc] px-4 py-6 sm:py-10">
      <div className="w-full max-w-[460px]">
        <VerifyEmailForm />
        <footer className="mt-4 text-center text-xs text-slate-600">© {new Date().getFullYear()} Konaki</footer>
      </div>
    </main>
  )
}
