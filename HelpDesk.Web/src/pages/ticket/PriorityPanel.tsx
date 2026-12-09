import type { TicketPriority } from '../../api/types'
import { ErrorBox } from '../../components/ErrorBox'
import { priorityLabel, priorityOrder } from '../../lib/labels'
import { useChangePriority } from './ticketActions'

export function PriorityPanel({ ticketId, priority }: { ticketId: string; priority: TicketPriority }) {
  const change = useChangePriority(ticketId)

  return (
    <div className="border-t border-line pt-5">
      <label htmlFor="priority" className="section-title">
        Приоритет
      </label>
      <select
        id="priority"
        // пока запрос идёт, показываем выбранное значение, а не старое
        value={change.isPending ? change.variables : priority}
        disabled={change.isPending}
        onChange={(e) => change.mutate(e.target.value as TicketPriority)}
        className="field mt-2 w-full"
      >
        {priorityOrder.map((p) => (
          <option key={p} value={p}>
            {priorityLabel[p]}
          </option>
        ))}
      </select>
      <div className={change.error ? 'mt-2' : ''}>
        <ErrorBox error={change.error} />
      </div>
    </div>
  )
}
