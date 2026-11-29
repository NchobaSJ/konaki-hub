import { notFound } from 'next/navigation'
import { DirectRequestDetail } from '@/modules/marketplace/components/direct-requests'

export default async function Page({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params
  if (!/^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id)) notFound()
  return <DirectRequestDetail id={id} />
}
