import { accountEndpoint } from '@/modules/identity/services/session-api'

export async function POST(request: Request, context: { params: Promise<{ id: string; providerId: string }> }) {
  const { id, providerId } = await context.params
  const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
  if (!guid.test(id) || !guid.test(providerId)) return new Response(null, { status: 404 })
  return accountEndpoint({ method: 'POST', path: `/api/marketplace/jobs/${id}/contact-reveals/${providerId}/block` })(request)
}
