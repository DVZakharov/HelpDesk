import { useState } from 'react'
import type { Member } from '../../api/types'
import { ErrorBox } from '../../components/ErrorBox'
import { useAssign, useUnassign } from './ticketActions'

type Props = {
  ticketId: string
  assigneeId: string | null
  agents: Member[]
}

export function AssigneePanel({ ticketId, assigneeId, agents }: Props) {
  const [agentId, setAgentId] = useState('')
  const assign = useAssign(ticketId)
  const unassign = useUnassign(ticketId)

  return (
    <div className="border-t border-line pt-5">
      <label htmlFor="assignee" className="section-title">
        Назначить исполнителя
      </label>
      <div className="mt-2 flex gap-2">
        <select
          id="assignee"
          value={agentId}
          onChange={(e) => setAgentId(e.target.value)}
          className="field min-w-0 flex-1"
        >
          <option value="">Выберите</option>
          {agents.map((m) => (
            <option key={m.userId} value={m.userId}>
              {m.displayName}
            </option>
          ))}
        </select>
        <button disabled={!agentId || assign.isPending} onClick={() => assign.mutate(agentId)} className="btn-secondary">
          Назначить
        </button>
      </div>

      {assigneeId && (
        <button disabled={unassign.isPending} onClick={() => unassign.mutate()} className="link mt-3 text-sm">
          Снять исполнителя
        </button>
      )}

      <div className={assign.error || unassign.error ? 'mt-2' : ''}>
        <ErrorBox error={assign.error ?? unassign.error} />
      </div>
    </div>
  )
}
