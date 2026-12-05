import { useState } from 'react'
import { Link } from 'react-router-dom'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { Paged, Ticket, TicketPriority, TicketStatus } from '../api/types'
import { PriorityBadge, StatusBadge } from '../components/Badges'
import { ErrorBox } from '../components/ErrorBox'
import { Highlight } from '../components/Highlight'
import { formatDate, priorityLabel, statusLabel } from '../lib/labels'
import { useDebouncedValue } from '../lib/useDebouncedValue'

const PAGE_SIZE = 20
const select = 'rounded-md border border-slate-300 px-2 py-1.5 text-sm'

export function TicketsPage() {
  const { api, tenantId } = useApi()
  const { isStaff } = useRole()

  const [search, setSearch] = useState('')
  const [status, setStatus] = useState<TicketStatus | ''>('')
  const [priority, setPriority] = useState<TicketPriority | ''>('')
  const [mine, setMine] = useState(false)
  const [page, setPage] = useState(1)

  // Запрос уходит, когда пользователь перестал печатать
  const q = useDebouncedValue(search.trim(), 300)
  const filtersActive = !!(q || status || priority || mine)

  const tickets = useQuery({
    queryKey: ['tickets', tenantId, q, status, priority, mine, page],
    queryFn: () => {
      const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) })
      if (q) params.set('q', q)
      if (status) params.set('status', status)
      if (priority) params.set('priority', priority)
      if (mine) params.set('mine', 'true')
      return api.get<Paged<Ticket>>(`/api/tickets?${params}`)
    },
    placeholderData: keepPreviousData,
  })

  const totalPages = tickets.data ? Math.max(1, Math.ceil(tickets.data.total / PAGE_SIZE)) : 1

  const resetFilters = () => {
    setSearch('')
    setStatus('')
    setPriority('')
    setMine(false)
    setPage(1)
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-lg font-semibold">{isStaff ? 'Все тикеты' : 'Мои тикеты'}</h1>
        <Link
          to="/tickets/new"
          className="rounded-md bg-indigo-600 px-3 py-1.5 text-sm font-medium text-white hover:bg-indigo-500"
        >
          Новый тикет
        </Link>
      </div>

      <div className="flex flex-wrap items-center gap-3">
        <input
          type="search"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value)
            setPage(1)
          }}
          placeholder="Поиск по теме и описанию…"
          title={'Несколько слов ищутся вместе. "Точная фраза" в кавычках, -слово исключает слово.'}
          className="min-w-64 flex-1 rounded-md border border-slate-300 px-3 py-1.5 text-sm focus:border-indigo-500 focus:outline-none"
        />

        <select
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as TicketStatus | '')
            setPage(1)
          }}
          className={select}
        >
          <option value="">Все статусы</option>
          {(Object.keys(statusLabel) as TicketStatus[]).map((s) => (
            <option key={s} value={s}>
              {statusLabel[s]}
            </option>
          ))}
        </select>

        <select
          value={priority}
          onChange={(e) => {
            setPriority(e.target.value as TicketPriority | '')
            setPage(1)
          }}
          className={select}
        >
          <option value="">Любой приоритет</option>
          {(Object.keys(priorityLabel) as TicketPriority[]).map((p) => (
            <option key={p} value={p}>
              {priorityLabel[p]}
            </option>
          ))}
        </select>

        {isStaff && (
          <label className="flex items-center gap-2 text-sm text-slate-600">
            <input
              type="checkbox"
              checked={mine}
              onChange={(e) => {
                setMine(e.target.checked)
                setPage(1)
              }}
            />
            Назначенные мне
          </label>
        )}

        {filtersActive && (
          <button onClick={resetFilters} className="text-sm text-indigo-600 hover:underline">
            Сбросить
          </button>
        )}
      </div>

      {tickets.isError && <ErrorBox error={tickets.error} />}
      {q && tickets.data && <p className="text-sm text-slate-500">Найдено: {tickets.data.total}</p>}

      <div className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
        {tickets.isPending && <div className="p-6 text-sm text-slate-500">Загрузка…</div>}
        {tickets.data?.items.length === 0 && (
          <div className="p-6 text-sm text-slate-500">
            {filtersActive ? 'Ничего не найдено. Попробуйте изменить запрос или фильтры.' : 'Тикетов пока нет'}
          </div>
        )}

        <ul className="divide-y divide-slate-200">
          {tickets.data?.items.map((t) => (
            <li key={t.id}>
              <Link to={`/tickets/${t.id}`} className="block p-4 hover:bg-slate-50">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="font-medium">
                    <Highlight text={t.subject} query={q} />
                  </span>
                  <div className="flex items-center gap-2">
                    <PriorityBadge priority={t.priority} />
                    <StatusBadge status={t.status} />
                  </div>
                </div>

                {q && (
                  <p className="mt-1 text-sm text-slate-600">
                    <Highlight text={t.description} query={q} maxLength={160} />
                  </p>
                )}

                <div className="mt-1 text-xs text-slate-500">
                  {t.authorName || 'Автор неизвестен'}
                  {t.assigneeName && ` → ${t.assigneeName}`} · обновлён {formatDate(t.updatedAt)}
                </div>
              </Link>
            </li>
          ))}
        </ul>
      </div>

      {tickets.data && tickets.data.total > PAGE_SIZE && (
        <div className="flex items-center justify-between text-sm">
          <button
            disabled={page <= 1}
            onClick={() => setPage((p) => p - 1)}
            className="rounded-md border border-slate-300 px-3 py-1 disabled:opacity-40"
          >
            Назад
          </button>
          <span className="text-slate-600">
            Страница {page} из {totalPages}
          </span>
          <button
            disabled={page >= totalPages}
            onClick={() => setPage((p) => p + 1)}
            className="rounded-md border border-slate-300 px-3 py-1 disabled:opacity-40"
          >
            Вперёд
          </button>
        </div>
      )}
    </div>
  )
}