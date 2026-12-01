import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { CreatedTicket, TicketPriority } from '../api/types'
import { ErrorBox } from '../components/ErrorBox'
import { priorityLabel } from '../lib/labels'

const input = 'mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none'

export function NewTicketPage() {
  const { api } = useApi()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [subject, setSubject] = useState('')
  const [description, setDescription] = useState('')
  const [priority, setPriority] = useState<TicketPriority>('Normal')

  const create = useMutation({
    mutationFn: () => api.post<CreatedTicket>('/api/tickets', { subject, description, priority }),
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
    <form onSubmit={submit} className="mx-auto max-w-2xl space-y-4 rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
      <h1 className="text-lg font-semibold">Новый тикет</h1>

      <label className="block text-sm">
        Тема
        <input className={input} value={subject} onChange={(e) => setSubject(e.target.value)} maxLength={200} />
      </label>

      <label className="block text-sm">
        Описание
        <textarea
          className={`${input} min-h-40`}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          maxLength={5000}
        />
      </label>

      <label className="block text-sm">
        Приоритет
        <select className={input} value={priority} onChange={(e) => setPriority(e.target.value as TicketPriority)}>
          {(Object.keys(priorityLabel) as TicketPriority[]).map((p) => (
            <option key={p} value={p}>
              {priorityLabel[p]}
            </option>
          ))}
        </select>
      </label>

      <ErrorBox error={create.error} />

      <div className="flex gap-3">
        <button
          disabled={create.isPending}
          className="rounded-md bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-500 disabled:opacity-50"
        >
          Создать
        </button>
        <button
          type="button"
          onClick={() => navigate('/tickets')}
          className="rounded-md border border-slate-300 px-4 py-2 text-sm hover:bg-slate-100"
        >
          Отмена
        </button>
      </div>
    </form>
  )
}