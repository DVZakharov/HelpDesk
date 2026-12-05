import { useMemo, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { HistoryItem, Member, Paged, Ticket, TicketComment, TicketStatus } from '../api/types'
import { Attachments } from '../components/Attachments'
import { PriorityBadge, StatusBadge } from '../components/Badges'
import { ErrorBox } from '../components/ErrorBox'
import { formatDate, statusLabel } from '../lib/labels'
import { useTicketRealtime } from '../realtime/useTicketRealtime'

const COMMENTS_PAGE_SIZE = 50

export function TicketPage() {
  const { id } = useParams<{ id: string }>()
  const { api, tenantId } = useApi()
  const { isStaff } = useRole()
  const auth = useAuth()
  const me = auth.user?.profile.sub
  const queryClient = useQueryClient()

  // События тикета в реальном времени и индикатор «печатает…»
  const { typingName, notifyTyping } = useTicketRealtime(id)

  const ticket = useQuery({
    queryKey: ['ticket', tenantId, id],
    queryFn: () => api.get<Ticket>(`/api/tickets/${id}`),
  })
  // Статусы, в которые этот пользователь может перевести тикет: правила только на сервере
  const transitions = useQuery({
    queryKey: ['ticket', tenantId, id, 'transitions'],
    queryFn: () => api.get<TicketStatus[]>(`/api/tickets/${id}/transitions`),
  })

  // Сначала последние комментарии; более ранние подгружаются по кнопке (курсор: время самого раннего загруженного)
  const comments = useInfiniteQuery({
    queryKey: ['comments', tenantId, id],
    initialPageParam: undefined as string | undefined,
    queryFn: ({ pageParam }) =>
      api.get<Paged<TicketComment>>(
        `/api/tickets/${id}/comments?pageSize=${COMMENTS_PAGE_SIZE}` +
          (pageParam ? `&before=${encodeURIComponent(pageParam)}` : ''),
      ),
    getNextPageParam: (last, all) => {
      const loaded = all.reduce((n, p) => n + p.items.length, 0)
      return last.items.length > 0 && loaded < last.total ? last.items[0].createdAt : undefined
    },
  })
  // Страницы идут от новых к старым, внутри страницы комментарии от старых к новым: показываем по порядку времени
  const commentItems = useMemo(() => {
    const seen = new Set<string>()
    return [...(comments.data?.pages ?? [])]
      .reverse()
      .flatMap((p) => p.items)
      .filter((c) => !seen.has(c.id) && !!seen.add(c.id))
  }, [comments.data])
  const history = useQuery({
    queryKey: ['history', tenantId, id],
    queryFn: () => api.get<HistoryItem[]>(`/api/tickets/${id}/history`),
  })
  const members = useQuery({
    queryKey: ['members', tenantId],
    queryFn: () => api.get<Member[]>('/api/members'),
    enabled: isStaff,
  })

  // Всё, что относится к этому тикету, и список тикетов
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['tickets'] })
    void queryClient.invalidateQueries({
      predicate: (q) => q.queryKey[1] === tenantId && q.queryKey[2] === id,
    })
  }

  const changeStatus = useMutation({
    mutationFn: (status: TicketStatus) => api.put<Ticket>(`/api/tickets/${id}/status`, { status }),
    onSuccess: refresh,
  })

  const [agentId, setAgentId] = useState('')
  const assign = useMutation({
    mutationFn: () => api.put<Ticket>(`/api/tickets/${id}/assignee`, { agentId }),
    onSuccess: refresh,
  })

  const [text, setText] = useState('')
  const [internal, setInternal] = useState(false)
  const addComment = useMutation({
    mutationFn: () => api.post<TicketComment>(`/api/tickets/${id}/comments`, { text, internal }),
    onSuccess: () => {
      setText('')
      setInternal(false)
      refresh()
    },
  })

  const submitComment = (e: FormEvent) => {
    e.preventDefault()
    addComment.mutate()
  }

  if (ticket.isPending) return <div className="text-sm text-slate-500">Загрузка…</div>
  if (ticket.isError) {
    return (
      <div className="space-y-3">
        <ErrorBox error={ticket.error} />
        <Link to="/tickets" className="text-sm text-indigo-600 hover:underline">
          ← К списку тикетов
        </Link>
      </div>
    )
  }

  const t = ticket.data
  const closed = t.status === 'Closed'
  const nextStatuses: TicketStatus[] = transitions.data ?? []
  const agents = members.data?.filter((m) => m.role !== 'client') ?? []

  return (
    <div className="space-y-4">
      <Link to="/tickets" className="text-sm text-indigo-600 hover:underline">
        ← К списку тикетов
      </Link>

      <div className="grid gap-6 lg:grid-cols-[1fr_20rem]">
        {/* Основная колонка: описание, вложения и переписка */}
        <div className="space-y-4">
          <div className="rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
            <h1 className="text-xl font-semibold">{t.subject}</h1>
            <p className="mt-3 whitespace-pre-wrap text-sm text-slate-700">{t.description}</p>
          </div>

          {id && <Attachments ticketId={id} canUpload={!closed} />}

          <div className="space-y-3">
            <h2 className="font-semibold">Переписка</h2>

            {comments.hasNextPage && (
              <button
                onClick={() => void comments.fetchNextPage()}
                disabled={comments.isFetchingNextPage}
                className="w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm text-slate-600 hover:bg-slate-100 disabled:opacity-50"
              >
                {comments.isFetchingNextPage ? 'Загрузка…' : 'Показать более ранние комментарии'}
              </button>
            )}

            {comments.data && commentItems.length === 0 && <p className="text-sm text-slate-500">Комментариев пока нет</p>}

            {commentItems.map((c) => {
              const mine = c.authorId === me
              const bubble = c.internal
                ? 'border border-amber-200 bg-amber-50'
                : mine
                  ? 'bg-indigo-600 text-white'
                  : 'border border-slate-200 bg-white'
              const meta = mine && !c.internal ? 'text-indigo-100' : 'text-slate-500'
              return (
                <div key={c.id} className={`flex ${mine ? 'justify-end' : 'justify-start'}`}>
                  <div className={`max-w-[85%] rounded-xl px-3 py-2 text-sm shadow-sm ${bubble}`}>
                    <div className={`mb-1 text-xs ${meta}`}>
                      {c.authorName} · {formatDate(c.createdAt)}
                      {c.internal && ' · внутренняя заметка'}
                    </div>
                    <div className="whitespace-pre-wrap">{c.text}</div>
                  </div>
                </div>
              )
            })}

            {typingName && <p className="text-xs text-slate-500">{typingName} печатает…</p>}

            {closed ? (
              <p className="rounded-md bg-slate-100 p-3 text-sm text-slate-600">
                Тикет закрыт, комментарии недоступны. Чтобы продолжить, откройте его заново.
              </p>
            ) : (
              <form onSubmit={submitComment} className="space-y-2 rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
                <textarea
                  value={text}
                  onChange={(e) => {
                    setText(e.target.value)
                    if (!internal) notifyTyping() // про внутренние заметки клиенту знать не нужно
                  }}
                  placeholder="Напишите сообщение…"
                  className="min-h-24 w-full rounded-md border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none"
                  maxLength={5000}
                />
                <ErrorBox error={addComment.error} />
                <div className="flex flex-wrap items-center justify-between gap-3">
                  {isStaff ? (
                    <label className="flex items-center gap-2 text-sm text-slate-600">
                      <input type="checkbox" checked={internal} onChange={(e) => setInternal(e.target.checked)} />
                      Внутренняя заметка (клиент её не увидит)
                    </label>
                  ) : (
                    <span />
                  )}
                  <button
                    disabled={addComment.isPending || !text.trim()}
                    className="rounded-md bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-500 disabled:opacity-50"
                  >
                    Отправить
                  </button>
                </div>
              </form>
            )}
          </div>
        </div>

        {/* Боковая колонка: сведения, действия, история */}
        <aside className="space-y-4">
          <div className="space-y-3 rounded-xl border border-slate-200 bg-white p-4 text-sm shadow-sm">
            <div className="flex items-center justify-between">
              <span className="text-slate-500">Статус</span>
              <StatusBadge status={t.status} />
            </div>
            <div className="flex items-center justify-between">
              <span className="text-slate-500">Приоритет</span>
              <PriorityBadge priority={t.priority} />
            </div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-slate-500">Автор</span>
              <span>{t.authorName || '—'}</span>
            </div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-slate-500">Исполнитель</span>
              <span>{t.assigneeName ?? 'не назначен'}</span>
            </div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-slate-500">Создан</span>
              <span>{formatDate(t.createdAt)}</span>
            </div>

            {nextStatuses.length > 0 && (
              <div className="border-t border-slate-100 pt-3">
                <div className="mb-2 text-slate-500">Изменить статус</div>
                <div className="flex flex-wrap gap-2">
                  {nextStatuses.map((s) => (
                    <button
                      key={s}
                      disabled={changeStatus.isPending}
                      onClick={() => changeStatus.mutate(s)}
                      className="rounded-md border border-slate-300 px-3 py-1 hover:bg-slate-100 disabled:opacity-50"
                    >
                      {statusLabel[s]}
                    </button>
                  ))}
                </div>
                <div className="mt-2">
                  <ErrorBox error={changeStatus.error} />
                </div>
              </div>
            )}

            {isStaff && !closed && (
              <div className="border-t border-slate-100 pt-3">
                <div className="mb-2 text-slate-500">Назначить исполнителя</div>
                <div className="flex gap-2">
                  <select
                    value={agentId}
                    onChange={(e) => setAgentId(e.target.value)}
                    className="min-w-0 flex-1 rounded-md border border-slate-300 px-2 py-1"
                  >
                    <option value="">Выберите…</option>
                    {agents.map((m) => (
                      <option key={m.userId} value={m.userId}>
                        {m.displayName}
                      </option>
                    ))}
                  </select>
                  <button
                    disabled={!agentId || assign.isPending}
                    onClick={() => assign.mutate()}
                    className="rounded-md bg-indigo-600 px-3 py-1 text-white hover:bg-indigo-500 disabled:opacity-50"
                  >
                    ОК
                  </button>
                </div>
                <div className="mt-2">
                  <ErrorBox error={assign.error} />
                </div>
              </div>
            )}
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-4 text-sm shadow-sm">
            <h3 className="mb-3 font-semibold">История</h3>
            <ul className="space-y-2">
              {history.data?.map((h) => (
                <li key={h.version}>
                  <div>{h.text}</div>
                  <div className="text-xs text-slate-500">
                    {h.actorName} · {formatDate(h.at)}
                  </div>
                </li>
              ))}
            </ul>
          </div>
        </aside>
      </div>
    </div>
  )
}