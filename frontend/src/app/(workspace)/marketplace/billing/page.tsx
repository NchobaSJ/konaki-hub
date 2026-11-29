import { BillingWorkspace } from '@/modules/marketplace/components/marketplace-billing'

export default async function Page({ searchParams }: { searchParams: Promise<{ plan?: string }> }) {
  const { plan } = await searchParams
  return <BillingWorkspace initialPlan={plan === 'Pro' ? 'Pro' : 'Basic'} />
}
