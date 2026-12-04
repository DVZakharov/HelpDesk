import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { AppNotification, NotificationList } from '../api/types'
import { formatDate } from '../lib/labels'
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
        aria-label="Уведомления"
        className="relative rounded-md border border-slate-300 px-2 py-1 text-slate-600 hover:bg-slate-100"
      >
        <svg
          viewBox="0 0 24 24"
          className="h-5 w-5"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.8"
          strokeLinecap="round"
          strokeLinejoin="round"
        >
          <path d="M18 8a6 6 0 1 0-12 0c0 7-3 9-3 9h18s-3-2-3-9" />
          <path d="M13.7 21a2 2 0 0 1-3.4 0" />
        </svg>
        {unread > 0 && (
          <span className="absolute -right-1.5 -top-1.5 grid h-4 min-w-4 place-items-center rounded-full bg-red-500 px-1 text-[10px] font-medium text-white">
            {unread > 99 ? '99+' : unread}
          </span>
        )}
      </button>

      {open && (
        <>
          <div className="fixed inset-0 z-10" onClick={() => setOpen(false)} />
          <div className="absolute right-0 z-20 mt-2 w-80 rounded-xl border border-slate-200 bg-white shadow-lg">
            <div className="flex items-center justify-between border-b border-slate-100 px-4 py-2">
              <span className="text-sm font-semibold">Уведомления</span>
              {unread > 0 && (
                <button
                  onClick={() => markAll.mutate()}
                  disabled={markAll.isPending}
                  className="text-xs text-indigo-600 hover:underline disabled:opacity-50"
                >
                  Прочитать все
                </button>
              )}
            </div>

            <ul className="max-h-96 divide-y divide-slate-100 overflow-y-auto">
              {list.data?.items.length === 0 && <li className="p-4 text-sm text-slate-500">Уведомлений пока нет</li>}
              {list.data?.items.map((n) => (
                <li key={n.id}>
                  <button
                    onClick={() => openNotification(n)}
                    className={`block w-full px-4 py-3 text-left text-sm hover:bg-slate-50 ${n.read ? '' : 'bg-indigo-50/60'}`}
                  >
                    <div className={n.read ? 'text-slate-600' : 'font-medium'}>{n.title}</div>
                    <div className="mt-0.5 text-xs text-slate-500">{formatDate(n.createdAt)}</div>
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