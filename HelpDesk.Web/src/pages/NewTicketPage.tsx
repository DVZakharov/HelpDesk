import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { CreatedTicket, TicketPriority } from '../api/types'
import { PriorityMark } from '../components/Badges'
import { ErrorBox } from '../components/ErrorBox'
import { priorityLabel } from '../lib/labels'

export function NewTicketPage() {
  const { api } = useApi()
  const { isStaff } = useRole()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [subject, setSubject] = useState('')
  const [description, setDescription] = useState('')
  const [priority, setPriority] = useState<TicketPriority>('Normal')

  const create = useMutation({
    mutationFn: () => api.post<CreatedTicket>('/api/tickets', { subject, description, ...(isStaff && { priority }) }),
    onSuccess: async (t) => {
      await queryClient.invalidateQueries({ queryKey: ['tickets'] })
      navigate(`/tickets/${t.id}`)
    },
  })

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate()
  }

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <div>
        <h1 className="page-title">Новый тикет</h1>
        <p className="mt-1.5 text-sm text-muted">
          Опишите, что вы делали, что ожидали и что получилось. Так проблему быстрее воспроизвести.
        </p>
      </div>

      <form onSubmit={submit} className="panel space-y-5 p-6">
        <div>
          <label htmlFor="subject" className="text-sm font-medium">
            Тема
          </label>
          <input
            id="subject"
            className="field mt-1.5"
            value={subject}
            onChange={(e) => setSubject(e.target.value)}
            maxLength={200}
            placeholder="Например: не приходит код подтверждения"
          />
        </div>

        <div>
          <label htmlFor="description" className="text-sm font-medium">
            Описание
          </label>
          <textarea
            id="description"
            className="field mt-1.5 min-h-40"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            maxLength={5000}
          />
        </div>

        {isStaff && (
        <fieldset>
          <legend className="text-sm font-medium">Приоритет</legend>
          <div className="mt-1.5 grid grid-cols-2 gap-2 sm:grid-cols-4" role="radiogroup">
            {(Object.keys(priorityLabel) as TicketPriority[]).map((p) => (
              <button
                key={p}
                type="button"
                role="radio"
                aria-checked={priority === p}
                onClick={() => setPriority(p)}
                className={`flex h-10 items-center justify-center rounded-lg border px-3 text-sm font-medium transition-colors ${
                  priority === p ? 'border-harbor bg-harbor/5 ring-1 ring-harbor' : 'border-line bg-surface hover:bg-wash'
                }`}
              >
                <PriorityMark priority={p} label />
              </button>
            ))}
          </div>
        </fieldset>
        )}

        <ErrorBox error={create.error} />

        <div className="flex gap-3">
          <button disabled={create.isPending} className="btn-primary">
            Создать тикет
          </button>
          <button type="button" onClick={() => navigate('/tickets')} className="btn-quiet">
            Отмена
          </button>
        </div>
      </form>
    </div>
  )
}
