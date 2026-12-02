import { quiet } from '@/modules/identity/components/workspace-shell'

export function ReviewPagination({ page, total, onPage }: { page: number; total: number; onPage: (page: number) => void }) {
  const pages = Math.max(1, Math.ceil(total / 20))
  return <nav aria-label="Review pages" className="mt-4 flex flex-wrap items-center justify-between gap-2">
    <span className="text-sm text-slate-600">{total.toLocaleString()} results · Page {Math.min(page, pages)} of {pages}</span>
    <div className="flex gap-2">
      <button type="button" className={quiet} disabled={page === 1} onClick={() => onPage(Math.min(page - 1, pages))}>Previous</button>
      <button type="button" className={quiet} disabled={page >= pages} onClick={() => onPage(page + 1)}>Next</button>
    </div>
  </nav>
}
