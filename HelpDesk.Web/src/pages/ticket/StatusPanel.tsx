import type { TicketStatus } from '../../api/types'
import { useConfirm } from '../../components/Confirm'
import { ErrorBox } from '../../components/ErrorBox'
import { StatusTrack } from '../../components/StatusTrack'
import { lifecycleStatus, statusLabel, statusOrder } from '../../lib/labels'
import { useChangeStatus } from './ticketActions'

type Props = {
  ticketId: string
  status: TicketStatus
  nextStatuses: TicketStatus[]
  isStaff: boolean
}

export function StatusPanel({ ticketId, status, nextStatuses, isStaff }: Props) {
  const changeStatus = useChangeStatus(ticketId)
  const confirm = useConfirm()

  const apply = async (next: TicketStatus) => {
    if (next === 'Closed') {
      const ok = await confirm({
        title: 'Закрыть тикет?',
        text: 'В закрытом тикете нельзя писать комментарии и прикреплять файлы. Вернуть его в работу сможет только сотрудник.',
        confirmLabel: 'Закрыть тикет',
        danger: true,
      })
      if (!ok) return
    }
    changeStatus.mutate(next)
  }

  const forward = !isStaff
    ? undefined
    : [...nextStatuses]
        .filter((s) => statusOrder.indexOf(s) > statusOrder.indexOf(lifecycleStatus(status)))
        .sort((x, y) => statusOrder.indexOf(x) - statusOrder.indexOf(y))[0]

  return (
    <div className="panel px-5 pb-4 pt-5">
      <StatusTrack status={status} />

      {status === 'Waiting' && (
        <p className="mt-4 rounded-lg bg-st-waiting/10 px-3 py-2 text-sm text-st-waiting">
          {isStaff
            ? 'Ждём ответа клиента. Часы SLA остановлены; когда клиент ответит, тикет вернётся в работу сам, а без ответа закроется автоматически.'
            : 'Сотрудник ждёт вашего ответа. Напишите комментарий ниже, и тикет вернётся в работу.'}
        </p>
      )}

      {nextStatuses.length > 0 && (
        <div className="mt-5 flex flex-wrap items-center gap-2 border-t border-line pt-4">
          <span className="mr-1 text-sm text-muted">
            {isStaff ? 'Перевести в статус' : 'Если вопрос решён, можно закрыть тикет'}
          </span>
          {nextStatuses.map((s) => (
            <button
              key={s}
              disabled={changeStatus.isPending}
              onClick={() => void apply(s)}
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
