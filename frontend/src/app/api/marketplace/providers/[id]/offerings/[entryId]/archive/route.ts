import { forwardSession } from '@/modules/identity/services/session-api'

const uuid = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i

export async function POST(request: Request, context: { params: Promise<{ id: string; entryId: string }> }) {
  const { id, entryId } = await context.params
  if (!uuid.test(id) || !uuid.test(entryId)) return new Response(null, { status: 404 })
  return forwardSession(request, { method: 'POST', path: `/api/marketplace/providers/${id}/offerings/${entryId}/archive` })
}
