import 'server-only'

export type Provider = {
  id: string; slug: string; type: string; name: string; headline: string; description: string;
  district: string; category: string; serviceAreas: string[]; businessPhone: string | null; businessEmail: string | null; supportsWhatsApp: boolean; facebookUrl: string | null; isVerified: boolean;
}
export type Job = {
  id: string; title: string; description: string; district: string; category: string;
  budget: number | null; deadline: string; status: string; postedBy: string;
}

export async function publicMarketplace<T>(path: string): Promise<T | null> {
  const base = process.env.API_INTERNAL_URL
  if (!base) throw new Error('Marketplace API is unavailable')
  const response = await fetch(new URL('/api/marketplace/' + path, base), {
    cache: 'no-store', signal: AbortSignal.timeout(8000),
  })
  if (response.status === 404) return null
  if (!response.ok) throw new Error('Marketplace API is unavailable')
  return await response.json() as T
}

export type Offering = {
  id: string; kind: 'listing' | 'project'; title: string; description: string; category: string;
  pricing?: string; price?: number; delivery?: string; duration?: string; photoIds: string[];
  providerName: string; providerSlug: string; district: string; businessPhone?: string;
}
