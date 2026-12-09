import type { TicketStatus } from '../../api/types'
import { ErrorBox } from '../../components/ErrorBox'
import { StatusTrack } from '../../components/StatusTrack'
import { statusLabel, statusOrder } from '../../lib/labels'
import { useChangeStatus } from './ticketActions'

type Props = {
  ticketId: string
  status: TicketStatus
  nextStatuses: TicketStatus[]
  isStaff: boolean
}

// Трек: где тикет сейчас и что можно сделать дальше
export function StatusPanel({ ticketId, status, nextStatuses, isStaff }: Props) {
  const changeStatus = useChangeStatus(ticketId)

  // Шаг вперёд по жизненному циклу выделяем главной кнопкой, остальные (вернуть, закрыть) вторичные
  const forward = !isStaff
    ? undefined
    : [...nextStatuses]
        .filter((s) => statusOrder.indexOf(s) > statusOrder.indexOf(status))
        .sort((x, y) => statusOrder.indexOf(x) - statusOrder.indexOf(y))[0]

  return (
    <div className="panel px-5 pb-4 pt-5">
      <StatusTrack status={status} />

      {nextStatuses.length > 0 && (
        <div className="mt-5 flex flex-wrap items-center gap-2 border-t border-line pt-4">
          <span className="mr-1 text-sm text-muted">
            {isStaff ? 'Перевести в статус' : 'Если вопрос решён, можно закрыть тикет'}
          </span>
          {nextStatuses.map((s) => (
            <button
              key={s}
              disabled={changeStatus.isPending}
              onClick={() => changeStatus.mutate(s)}
              className={`btn-sm ${s === forward ? 'btn-primary' : 'btn-secondary'}`}
            >
              {isStaff ? statusLabel[s] : 'Закрыть тикет'}
            </button>
          ))}
        </div>
      )}
      <div className={changeStatus.error ? 'mt-3' : ''}>
        <ErrorBox error={changeStatus.error} />
      </div>
    </div>
  )
}
