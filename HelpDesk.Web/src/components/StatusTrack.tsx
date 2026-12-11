import type { TicketStatus } from '../api/types'
import { lifecycleStatus, statusLabel, statusOrder } from '../lib/labels'
import { Icon } from './Icons'

const ring: Record<TicketStatus, string> = {
  Open: 'border-st-open',
  InProgress: 'border-st-progress',
  Waiting: 'border-st-waiting',
  Resolved: 'border-st-resolved',
  Closed: 'border-st-closed',
}
const dot: Record<TicketStatus, string> = {
  Open: 'bg-st-open',
  InProgress: 'bg-st-progress',
  Waiting: 'bg-st-waiting',
  Resolved: 'bg-st-resolved',
  Closed: 'bg-st-closed',
}
const text: Record<TicketStatus, string> = {
  Open: 'text-st-open',
  InProgress: 'text-st-progress',
  Waiting: 'text-st-waiting',
  Resolved: 'text-st-resolved',
  Closed: 'text-st-closed',
}

export function StatusTrack({ status }: { status: TicketStatus }) {
  const current = statusOrder.indexOf(lifecycleStatus(status))
  const waiting = status === 'Waiting'

  return (
    <ol className="flex items-start" aria-label="Жизненный цикл тикета">
      {statusOrder.map((s, i) => {
        const done = i < current
        const here = i === current
        // На шаге «В работе» при ожидании показываем, что тикет ждёт клиента
        const shown: TicketStatus = here && waiting ? 'Waiting' : s
        return (
          <li
            key={s}
            aria-current={here ? 'step' : undefined}
            className="relative flex min-w-0 flex-1 flex-col items-center gap-1.5 text-center"
          >
            {i > 0 && (
              <span
                aria-hidden="true"
                className={`absolute right-1/2 top-[0.6875rem] h-0.5 w-full transition-colors ${i <= current ? 'bg-harbor' : 'bg-line'}`}
              />
            )}

            <span
              aria-hidden="true"
              className={`relative z-10 grid h-6 w-6 place-items-center rounded-full border-2 transition-colors ${
                done ? 'border-harbor bg-harbor text-white' : `bg-surface ${here ? ring[shown] : 'border-line'}`
              }`}
            >
              {done && <Icon name="check" className="h-3.5 w-3.5" />}
              {here && <span className={`h-2.5 w-2.5 rounded-full ${dot[shown]}`} />}
            </span>

            <span className={`text-xs ${here ? `font-semibold ${text[shown]}` : done ? 'text-ink' : 'text-muted'}`}>
              {statusLabel[shown]}
            </span>
          </li>
        )
      })}
    </ol>
  )
}
