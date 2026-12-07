import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { AppNotification, NotificationList } from '../api/types'
import { formatRelative } from '../lib/labels'
import { Icon } from './Icons'
import { useInbox } from '../realtime/useInbox'

export function NotificationBell() {
  const { api, tenantId } = useApi()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)

  useInbox() // живое подключение: новые уведомления приходят сами

  const list = useQuery({
    queryKey: ['notifications', tenantId],
    queryFn: () => api.get<NotificationList>('/api/notifications?limit=30'),
    enabled: !!tenantId,
  })

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['notifications', tenantId] })

  const markRead = useMutation({
    mutationFn: (id: string) => api.post<AppNotification>(`/api/notifications/${id}/read`),
    onSuccess: refresh,
  })
  const markAll = useMutation({
    mutationFn: () => api.post<NotificationList>('/api/notifications/read-all'),
    onSuccess: refresh,
  })

  const unread = list.data?.unread ?? 0

  const openNotification = (n: AppNotification) => {
    if (!n.read) markRead.mutate(n.id)
    setOpen(false)
    if (n.ticketId) navigate(`/tickets/${n.ticketId}`)
  }

  return (
    <div className="relative">
      <button
        onClick={() => setOpen((v) => !v)}
        aria-label={unread > 0 ? `Уведомления, непрочитанных: ${unread}` : 'Уведомления'}
        aria-expanded={open}
        className="relative grid h-9 w-9 place-items-center rounded-lg text-white/80 transition-colors hover:bg-white/10 hover:text-white"
      >
        <Icon name="bell" />
        {unread > 0 && (
          <span className="absolute right-0.5 top-0.5 grid h-4 min-w-4 place-items-center rounded-full bg-pr-urgent px-1 text-[0.625rem] font-semibold text-white">
            {unread > 99 ? '99+' : unread}
          </span>
        )}
      </button>

      {open && (
        <>
          <div className="fixed inset-0 z-20" onClick={() => setOpen(false)} />
          <div className="absolute right-0 z-30 mt-2 w-80 max-w-[calc(100vw-2rem)] overflow-hidden rounded-xl border border-line bg-white text-ink shadow-xl lg:left-0 lg:right-auto">
            <div className="flex items-center justify-between border-b border-line px-4 py-2.5">
              <span className="section-title">Уведомления</span>
              {unread > 0 && (
                <button
                  onClick={() => markAll.mutate()}
                  disabled={markAll.isPending}
                  className="link text-xs disabled:opacity-50"
                >
                  Прочитать все
                </button>
              )}
            </div>

            <ul className="max-h-96 divide-y divide-line overflow-y-auto">
              {list.data?.items.length === 0 && (
                <li className="px-4 py-6 text-center text-sm text-muted">Пока тихо: новых событий нет</li>
              )}
              {list.data?.items.map((n) => (
                <li key={n.id}>
                  <button
                    onClick={() => openNotification(n)}
                    className="flex w-full gap-3 px-4 py-3 text-left text-sm transition-colors hover:bg-paper"
                  >
                    <span
                      aria-hidden="true"
                      className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${n.read ? 'bg-transparent' : 'bg-lagoon'}`}
                    />
                    <span className="min-w-0">
                      <span className={`block ${n.read ? 'text-muted' : 'font-medium'}`}>{n.title}</span>
                      <span className="mt-0.5 block text-xs text-muted">{formatRelative(n.createdAt)}</span>
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          </div>
        </>
      )}
    </div>
  )
}
