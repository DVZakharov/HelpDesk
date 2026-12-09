import { useMemo } from 'react'
import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useApi } from '../../api/ApiProvider'
import type { CommentsPage, HistoryItem, Member, Ticket, TicketStatus } from '../../api/types'

const COMMENTS_PAGE_SIZE = 50

export function useTicket(id: string | undefined) {
  const { api, tenantId } = useApi()
  return useQuery({
    queryKey: ['ticket', tenantId, id],
    queryFn: () => api.get<Ticket>(`/api/tickets/${id}`),
  })
}

// Статусы, в которые этот пользователь может перевести тикет: правила только на сервере
export function useTransitions(id: string | undefined) {
  const { api, tenantId } = useApi()
  return useQuery({
    queryKey: ['ticket', tenantId, id, 'transitions'],
    queryFn: () => api.get<TicketStatus[]>(`/api/tickets/${id}/transitions`),
  })
}

// Сначала последние комментарии; более ранние подгружаются по кнопке (курсор берём из ответа сервера)
export function useTicketComments(id: string | undefined) {
  const { api, tenantId } = useApi()
  const query = useInfiniteQuery({
    queryKey: ['comments', tenantId, id],
    initialPageParam: undefined as string | undefined,
    queryFn: ({ pageParam }) =>
      api.get<CommentsPage>(
        `/api/tickets/${id}/comments?pageSize=${COMMENTS_PAGE_SIZE}` +
          (pageParam ? `&before=${encodeURIComponent(pageParam)}` : ''),
      ),
    getNextPageParam: (last) => last.nextBefore ?? undefined,   // курсор считает сервер
  })

  // Страницы идут от новых к старым, внутри страницы комментарии от старых к новым: показываем по порядку времени
  const items = useMemo(() => {
    const seen = new Set<string>()
    return [...(query.data?.pages ?? [])]
      .reverse()
      .flatMap((p) => p.items)
      .filter((c) => !seen.has(c.id) && !!seen.add(c.id))
  }, [query.data])

  return { query, items }
}

export type TicketComments = ReturnType<typeof useTicketComments>

export function useTicketHistory(id: string | undefined) {
  const { api, tenantId } = useApi()
  return useQuery({
    queryKey: ['history', tenantId, id],
    queryFn: () => api.get<HistoryItem[]>(`/api/tickets/${id}/history`),
  })
}

// Сотрудники, которых можно назначить исполнителем (список участников доступен только персоналу)
export function useAgents(enabled: boolean) {
  const { api, tenantId } = useApi()
  const members = useQuery({
    queryKey: ['members', tenantId],
    queryFn: () => api.get<Member[]>('/api/members'),
    enabled,
  })
  return useMemo(() => members.data?.filter((m) => m.role !== 'client') ?? [], [members.data])
}
