import Link from 'next/link'
import { publicMarketplace } from '@/modules/marketplace/services/public-marketplace'
import type { Plan } from '@/modules/marketplace/components/marketplace-billing'
import { marketButton, marketWidth } from '@/modules/marketplace/components/market-shell'

const allowance = (value: number | null) => value === null ? 'Unlimited' : String(value)
const questions = [
  ['Is Free Forever really free?', 'Yes. You can publish your business profile, receive enquiries and reviews, and send three direct quotations each month.'],
  ['How does the Pro trial work?', 'Eligible providers can activate a 14-day Pro trial in Subscriptions without entering a payment method.'],
  ['What happens when my trial ends?', 'Your account moves to Free Forever unless you have activated a paid plan.'],
  ['How many bids can I submit?', 'Starter includes 15 competitive bids per monthly usage period. Pro removes that plan limit.'],
  ['Can I contact customers directly?', 'Eligible Pro providers can reveal only the methods a customer explicitly opted to share for a matching open job.'],
  ['What happens if I downgrade?', 'The lower plan’s limits apply. You can still manage existing agreements and choose which content stays active.'],
  ['Will my profile be deleted?', 'Your profile, bookings and historical marketplace records stay in place.'],
]

export default async function Page() {
  const catalogue = await publicMarketplace<{ plans: Plan[] }>('billing/plans').catch(() => null)
  const plans = catalogue?.plans.filter(plan => ['Free', 'Basic', 'Pro'].includes(plan.code)) ?? []
  const features: [string, (plan: Plan) => string][] = [
    ['Public profile, QR code and reviews', () => 'Included'],
    ['Direct enquiries and basic profile views', () => 'Included'],
    ['Service categories', plan => allowance(plan.categoryLimit)],
    ['Published listings', plan => allowance(plan.listingLimit)],
    ['Portfolio photos', plan => allowance(plan.portfolioLimit)],
    ['Direct quotations per month', plan => allowance(plan.directQuoteLimit)],
    ['Competitive bids per month', plan => allowance(plan.bidLimit)],
    ['Customer-approved contact unlock', plan => plan.contactReveal ? 'Included' : '—'],
    ['Automatic opportunity alerts', plan => plan.matchingEmail ? 'Included' : '—'],
  ]
  return <main className={`${marketWidth} py-12`}>
    <header className="mx-auto mb-10 text-center"><h1 className="text-4xl font-bold text-[#163e35]">Invest in your next opportunity</h1>
      <p className="mt-3 text-slate-600">Start for free. Upgrade when you’re ready to grow your business.</p></header>
    {!plans.length && <p role="status">Plans are temporarily unavailable.</p>}
    <div className="grid gap-4 md:grid-cols-3">{plans.map(plan => <article key={plan.code}
      className={`flex flex-col rounded-2xl border bg-white p-5 shadow-sm ${plan.contactReveal ? 'border-[#163e35]' : 'border-slate-200'}`}>
      <h2 className="text-xl font-semibold text-[#163e35]">{plan.name}</h2>
      <p className="my-3 text-3xl font-bold">M{plan.monthlyPrice}<span className="text-sm font-normal"> / month</span></p>
      <ul className="mb-6 flex-1 space-y-2 text-sm">{features.map(([label, value]) => <li key={label}>{label} · {value(plan)}</li>)}</ul>
      <Link className={marketButton} href={`/marketplace/billing?plan=${plan.code}`}>{plan.contactReveal ? 'Explore Pro and the trial' : `Choose ${plan.name}`}</Link>
    </article>)}</div>
    {!!plans.length && <section className="mt-10"><h2 className="text-xl font-semibold text-[#163e35]">Compare plans</h2>
      <div className="mt-3 overflow-x-auto" tabIndex={0} aria-label="Plan comparison">
        <table className="w-full border-collapse text-sm"><thead><tr><th scope="col" className="p-2 text-left">Capability</th>
          {plans.map(plan => <th scope="col" key={plan.code} className="p-2 text-left">{plan.name}</th>)}</tr></thead>
          <tbody>{features.map(([label,value]) => <tr className="border-t border-slate-200" key={label}><th scope="row" className="p-2 text-left font-medium">{label}</th>
            {plans.map(plan => <td className="p-2" key={plan.code}>{value(plan)}</td>)}</tr>)}</tbody>
        </table>
      </div>
    </section>}
    <section className="mx-auto mt-10 max-w-3xl"><h2 className="mb-4 text-xl font-semibold text-[#163e35]">Questions about plans</h2>
      {questions.map(([question, answer]) => <details className="border-t border-slate-200 py-3" key={question}>
        <summary className="cursor-pointer font-semibold">{question}</summary><p className="mt-2 text-sm text-slate-700">{answer}</p>
      </details>)}
    </section>
  </main>
}
