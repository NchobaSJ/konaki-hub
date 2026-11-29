import { accountEndpoint } from '@/modules/identity/services/session-api'

export async function POST(request: Request, context: { params: Promise<{ id: string; termId: string }> }) {
  const { id, termId } = await context.params
  const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
  if (!guid.test(id) || !guid.test(termId)) return new Response(null, { status: 404 })
  return accountEndpoint({ method: 'POST', path: `/api/admin/providers/${id}/complimentary/${termId}/revoke` })(request)
}
