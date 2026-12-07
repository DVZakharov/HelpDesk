import { useMemo, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { HistoryItem, Member, Paged, Ticket, TicketComment, TicketStatus } from '../api/types'
import { Attachments } from '../components/Attachments'
import { Avatar } from '../components/Avatar'
import { PriorityMark } from '../components/Badges'
import { ErrorBox } from '../components/ErrorBox'
import { Icon } from '../components/Icons'
import { StatusTrack } from '../components/StatusTrack'
import { formatDate, statusLabel, statusOrder } from '../lib/labels'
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

  if (ticket.isPending) return <div className="text-sm text-muted">Загрузка…</div>
  if (ticket.isError) {
    return (
      <div className="space-y-3">
        <ErrorBox error={ticket.error} />
        <Link to="/tickets" className="link text-sm">
          К списку тикетов
        </Link>
      </div>
    )
  }

  const t = ticket.data
  const closed = t.status === 'Closed'
  const nextStatuses: TicketStatus[] = transitions.data ?? []
  // Шаг вперёд по жизненному циклу выделяем главной кнопкой, остальные (вернуть, закрыть) вторичные
  const forward = !isStaff ? undefined : [...nextStatuses]
    .filter((s) => statusOrder.indexOf(s) > statusOrder.indexOf(t.status))
    .sort((x, y) => statusOrder.indexOf(x) - statusOrder.indexOf(y))[0]
  const agents = members.data?.filter((m) => m.role !== 'client') ?? []
  const noteMode = isStaff && internal

  return (
    <div className="space-y-6">
      <Link to="/tickets" className="inline-flex items-center gap-1 text-sm text-muted transition-colors hover:text-ink">
        <Icon name="back" className="h-4 w-4" />
        {isStaff ? 'Все тикеты' : 'Мои тикеты'}
      </Link>

      <div className="grid gap-8 lg:grid-cols-[minmax(0,1fr)_17rem]">
        {/* Основная колонка: суть обращения, вложения и переписка */}
        <div className="min-w-0 space-y-6">
          <div>
            <h1 className="page-title">{t.subject}</h1>
            <div className="mt-2 flex flex-wrap items-center gap-x-5 gap-y-1.5 text-sm text-muted">
              <span className="inline-flex items-center gap-2">
                <Avatar name={t.authorName} size="sm" title={false} />
                {t.authorName || 'Автор неизвестен'}
              </span>
              <span>Создан {formatDate(t.createdAt)}</span>
              <PriorityMark priority={t.priority} label />
            </div>
          </div>

          {/* Трек: где тикет сейчас и что можно сделать дальше */}
          <div className="panel px-5 pb-4 pt-5">
            <StatusTrack status={t.status} />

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

          <div className="panel p-5">
            <p className="whitespace-pre-wrap leading-relaxed">{t.description}</p>
          </div>

          {id && <Attachments ticketId={id} canUpload={!closed} />}

          <section className="space-y-5" aria-labelledby="thread-title">
            <h2 id="thread-title" className="section-title">
              Переписка
            </h2>

            {comments.hasNextPage && (
              <button
                onClick={() => void comments.fetchNextPage()}
                disabled={comments.isFetchingNextPage}
                className="btn-secondary btn-sm w-full"
              >
                {comments.isFetchingNextPage ? 'Загрузка…' : 'Показать более ранние комментарии'}
              </button>
            )}

            {comments.data && commentItems.length === 0 && (
              <p className="text-sm text-muted">
                {closed ? 'Комментариев не было.' : 'Комментариев пока нет. Напишите первым.'}
              </p>
            )}

            <ol className="space-y-5">
              {commentItems.map((c) => (
                <li key={c.id} className="flex gap-3">
                  <Avatar name={c.authorName} title={false} />
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-baseline gap-x-2">
                      <span className="font-medium">{c.authorName}</span>
                      {c.authorId === me && <span className="text-xs text-muted">это вы</span>}
                      <time dateTime={c.createdAt} className="text-xs text-muted">
                        {formatDate(c.createdAt)}
                      </time>
                    </div>

                    {c.internal ? (
                      <div className="mt-1.5 rounded-lg border border-dashed border-note-line bg-note px-3 py-2">
                        <div className="mb-1 flex items-center gap-1.5 text-xs font-medium text-[#7a5d00]">
                          <Icon name="lock" className="h-3.5 w-3.5" />
                          Внутренняя заметка, клиент её не видит
                        </div>
                        <div className="whitespace-pre-wrap leading-relaxed">{c.text}</div>
                      </div>
                    ) : (
                      <div className="mt-1 whitespace-pre-wrap leading-relaxed">{c.text}</div>
                    )}
                  </div>
                </li>
              ))}
            </ol>

            {typingName && <p className="text-xs text-muted">{typingName} печатает…</p>}

            {closed ? (
              <p className="rounded-lg bg-wash px-4 py-3 text-sm text-muted">
                Тикет закрыт, писать в него нельзя. Чтобы продолжить, откройте его заново.
              </p>
            ) : (
              <form
                onSubmit={submitComment}
                className={`space-y-3 rounded-xl border p-4 transition-colors ${
                  noteMode ? 'border-note-line bg-note' : 'border-line bg-white'
                }`}
              >
                {isStaff && (
                  <div className="inline-flex rounded-lg bg-black/5 p-0.5 text-sm" role="radiogroup" aria-label="Тип сообщения">
                    {[
                      { value: false, label: 'Ответ клиенту' },
                      { value: true, label: 'Внутренняя заметка' },
                    ].map((o) => (
                      <button
                        key={String(o.value)}
                        type="button"
                        role="radio"
                        aria-checked={internal === o.value}
                        onClick={() => setInternal(o.value)}
                        className={`rounded-md px-3 py-1 font-medium transition-colors ${
                          internal === o.value ? 'bg-white text-ink shadow-sm' : 'text-muted hover:text-ink'
                        }`}
                      >
                        {o.label}
                      </button>
                    ))}
                  </div>
                )}

                <textarea
                  value={text}
                  onChange={(e) => {
                    setText(e.target.value)
                    if (!internal) notifyTyping() // про внутренние заметки клиенту знать не нужно
                  }}
                  placeholder={noteMode ? 'Заметка для коллег: клиент её не увидит' : 'Напишите сообщение'}
                  aria-label="Текст сообщения"
                  className="field min-h-24"
                  maxLength={5000}
                />
                <ErrorBox error={addComment.error} />
                <div className="flex justify-end">
                  <button disabled={addComment.isPending || !text.trim()} className="btn-primary">
                    {noteMode ? 'Добавить заметку' : 'Отправить'}
                  </button>
                </div>
              </form>
            )}
          </section>
        </div>

        {/* Боковая колонка: сведения, назначение, история */}
        <aside className="min-w-0 space-y-6 lg:sticky lg:top-9 lg:self-start">
          <dl className="space-y-3 text-sm">
            <div className="flex items-center justify-between gap-3">
              <dt className="text-muted">Исполнитель</dt>
              <dd className="flex min-w-0 items-center gap-2">
                <Avatar name={t.assigneeName} size="sm" title={false} />
                <span className="truncate">{t.assigneeName ?? 'Не назначен'}</span>
              </dd>
            </div>
            <div className="flex items-center justify-between gap-3">
              <dt className="text-muted">Автор</dt>
              <dd className="truncate">{t.authorName || '—'}</dd>
            </div>
            <div className="flex items-center justify-between gap-3">
              <dt className="text-muted">Обновлён</dt>
              <dd>{formatDate(t.updatedAt)}</dd>
            </div>
          </dl>

          {isStaff && !closed && (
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
                <button disabled={!agentId || assign.isPending} onClick={() => assign.mutate()} className="btn-secondary">
                  Назначить
                </button>
              </div>
              <div className={assign.error ? 'mt-2' : ''}>
                <ErrorBox error={assign.error} />
              </div>
            </div>
          )}

          <div className="border-t border-line pt-5">
            <h2 className="section-title">История</h2>
            {/* Хронология: вертикальная линия с точками, потому что события идут одно за другим */}
            <ol className="mt-3 border-l border-line">
              {history.data?.map((h) => (
                <li key={h.version} className="relative pb-4 pl-4 last:pb-0">
                  <span aria-hidden="true" className="absolute -left-[0.2rem] top-1.5 h-[0.4rem] w-[0.4rem] rounded-full bg-muted/60" />
                  <div className="text-sm">{h.text}</div>
                  <div className="text-xs text-muted">
                    {h.actorName}, {formatDate(h.at)}
                  </div>
                </li>
              ))}
            </ol>
          </div>
        </aside>
      </div>
    </div>
  )
}
