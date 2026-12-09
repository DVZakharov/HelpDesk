import type { HistoryItem } from '../../api/types'
import { formatDate } from '../../lib/labels'

export function TicketHistory({ items }: { items: HistoryItem[] | undefined }) {
  return (
    <div className="border-t border-line pt-5">
      <h2 className="section-title">История</h2>
      {/* Хронология: вертикальная линия с точками, потому что события идут одно за другим */}
      <ol className="mt-3 border-l border-line">
        {items?.map((h) => (
          <li key={h.version} className="relative pb-4 pl-4 last:pb-0">
            <span aria-hidden="true" className="absolute -left-[0.2rem] top-1.5 h-[0.4rem] w-[0.4rem] rounded-full bg-muted/60" />
            <div className="text-sm">{h.text}</div>
            <div className="text-xs text-muted">
              {h.actorName}, {formatDate(h.at)}
            </div>
          </li>
        ))}
      </ol>
    </div>
  )
}
