import { useState } from 'react'
import { Link } from 'react-router-dom'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { Paged, Ticket, TicketPriority, TicketStatus } from '../api/types'
import { Avatar } from '../components/Avatar'
import { PriorityMark, StatusBadge } from '../components/Badges'
import { EmptyState } from '../components/EmptyState'
import { ErrorBox } from '../components/ErrorBox'
import { Highlight } from '../components/Highlight'
import { Icon } from '../components/Icons'
import { SlaFlag } from '../components/SlaFlag'
import { formatDate, formatRelative, priorityLabel, statusLabel } from '../lib/labels'
import { useDebouncedValue } from '../lib/useDebouncedValue'

const PAGE_SIZE = 20

const statusTabs: { value: TicketStatus | ''; label: string }[] = [
  { value: '', label: 'Все' },
  { value: 'Open', label: statusLabel.Open },
  { value: 'InProgress', label: statusLabel.InProgress },
  { value: 'Waiting', label: 'Ждут клиента' },
  { value: 'Resolved', label: statusLabel.Resolved },
  { value: 'Closed', label: statusLabel.Closed },
]

export function TicketsPage() {
  const { api, tenantId } = useApi()
  const { isStaff } = useRole()

  const [search, setSearch] = useState('')
  const [status, setStatus] = useState<TicketStatus | ''>('')
  const [priority, setPriority] = useState<TicketPriority | ''>('')
  const [mine, setMine] = useState(false)
  const [page, setPage] = useState(1)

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
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="page-title">{isStaff ? 'Все тикеты' : 'Мои тикеты'}</h1>
        <Link to="/tickets/new" className="btn-primary">
          <Icon name="plus" className="h-4 w-4" />
          Новый тикет
        </Link>
      </div>

      <div className="flex gap-1 overflow-x-auto shadow-[inset_0_-1px_0_var(--color-line)]" role="group" aria-label="Фильтр по статусу">
        {statusTabs.map((tab) => {
          const active = status === tab.value
          return (
            <button
              key={tab.value || 'all'}
              aria-pressed={active}
              onClick={() => {
                setStatus(tab.value)
                setPage(1)
              }}
              className={`whitespace-nowrap border-b-2 px-3 py-2 text-sm font-medium transition-colors ${
                active ? 'border-harbor text-ink' : 'border-transparent text-muted hover:text-ink'
              }`}
            >
              {tab.label}
            </button>
          )
        })}
      </div>

      <div className="flex flex-wrap items-center gap-3">
        <div className="relative min-w-64 flex-1">
          <Icon name="search" className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-muted" />
          <input
            type="search"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value)
              setPage(1)
            }}
            placeholder="Поиск по теме и описанию"
            aria-label="Поиск по теме и описанию"
            title={'Несколько слов ищутся вместе. "Точная фраза" в кавычках, -слово исключает слово.'}
            className="field pl-9"
          />
        </div>

        <select
          value={priority}
          onChange={(e) => {
            setPriority(e.target.value as TicketPriority | '')
            setPage(1)
          }}
          aria-label="Приоритет"
          className="field w-auto"
        >
          <option value="">Любой приоритет</option>
          {(Object.keys(priorityLabel) as TicketPriority[]).map((p) => (
            <option key={p} value={p}>
              {priorityLabel[p]}
            </option>
          ))}
        </select>

        {isStaff && (
          <label
            className={`flex h-9 cursor-pointer items-center gap-2 rounded-lg border px-3 text-sm transition-colors ${
              mine ? 'border-harbor bg-harbor text-white' : 'border-line bg-surface text-ink hover:bg-wash'
            }`}
          >
            <input
              type="checkbox"
              checked={mine}
              onChange={(e) => {
                setMine(e.target.checked)
                setPage(1)
              }}
              className="sr-only"
            />
            Назначенные мне
          </label>
        )}

        {filtersActive && (
          <button onClick={resetFilters} className="link text-sm">
            Сбросить
          </button>
        )}
      </div>

      {tickets.isError && <ErrorBox error={tickets.error} />}
      {q && tickets.data && <p className="text-sm text-muted">Найдено: {tickets.data.total}</p>}

      <div className="panel overflow-hidden">
        {tickets.isPending && <div className="p-6 text-sm text-muted">Загрузка…</div>}

        {tickets.data?.items.length === 0 && (
          <EmptyState
            icon={filtersActive ? 'search' : 'inbox'}
            title={filtersActive ? 'Ничего не найдено' : 'Тикетов пока нет'}
            text={
              filtersActive
                ? 'Измените запрос или сбросьте фильтры.'
                : isStaff
                  ? 'Обращения клиентов появятся здесь, как только они их создадут.'
                  : 'Опишите проблему, и ответ появится в этом же тикете.'
            }
            action={
              filtersActive ? (
                <button onClick={resetFilters} className="btn-secondary">
                  Сбросить фильтры
                </button>
              ) : !isStaff ? (
                <Link to="/tickets/new" className="btn-primary">
                  Создать тикет
                </Link>
              ) : undefined
            }
          />
        )}

        <ul className="divide-y divide-line">
          {tickets.data?.items.map((t) => (
            <li key={t.id}>
              <Link
                to={`/tickets/${t.id}`}
                className="grid grid-cols-[1.25rem_minmax(0,1fr)] items-center gap-x-4 gap-y-2 px-4 py-3.5 transition-colors hover:bg-paper sm:grid-cols-[1.25rem_minmax(0,1fr)_auto]"
              >
                <PriorityMark priority={t.priority} />

                <div className="min-w-0">
                  <div className="flex items-center gap-2">
                    <div className="line-clamp-2 min-w-0 font-medium sm:line-clamp-1">
                      <Highlight text={t.subject} query={q} />
                    </div>
                    {isStaff && <SlaFlag ticket={t} />}
                  </div>
                  <div className="mt-0.5 truncate text-sm text-muted">
                    {q ? (
                      <Highlight text={t.description} query={q} maxLength={160} />
                    ) : (
                      <>
                        <span className="text-ink/80">{t.authorName || 'Автор неизвестен'}</span>
                        {': '}
                        {t.description}
                      </>
                    )}
                  </div>
                </div>

                <div className="col-start-2 flex items-center gap-4 sm:col-start-3">
                  <span className="w-24">
                    <StatusBadge status={t.status} />
                  </span>
                  <Avatar name={t.assigneeName} size="sm" />
                  <span className="w-24 text-right text-xs text-muted" title={formatDate(t.updatedAt)}>
                    {formatRelative(t.updatedAt)}
                  </span>
                </div>
              </Link>
            </li>
          ))}
        </ul>
      </div>

      {tickets.data && tickets.data.total > PAGE_SIZE && (
        <div className="flex items-center justify-between text-sm">
          <button disabled={page <= 1} onClick={() => setPage((p) => p - 1)} className="btn-secondary btn-sm">
            Назад
          </button>
          <span className="text-muted">
            Страница {page} из {totalPages}
          </span>
          <button disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)} className="btn-secondary btn-sm">
            Вперёд
          </button>
        </div>
      )}
    </div>
  )
}
