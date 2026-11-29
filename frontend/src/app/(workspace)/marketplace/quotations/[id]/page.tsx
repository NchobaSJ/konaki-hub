import { QuotationDetail } from '@/modules/marketplace/components/quotation-detail'

export default async function Page({ params }: { params: Promise<{ id: string }> }) {
  return <QuotationDetail id={(await params).id} />
}
