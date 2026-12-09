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

export function useTransitions(id: string | undefined) {
  const { api, tenantId } = useApi()
  return useQuery({
    queryKey: ['ticket', tenantId, id, 'transitions'],
    queryFn: () => api.get<TicketStatus[]>(`/api/tickets/${id}/transitions`),
  })
}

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
    getNextPageParam: (last) => last.nextBefore ?? undefined,
  })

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

export function useAgents(enabled: boolean) {
  const { api, tenantId } = useApi()
  const members = useQuery({
    queryKey: ['members', tenantId],
    queryFn: () => api.get<Member[]>('/api/members'),
    enabled,
  })
  return useMemo(() => members.data?.filter((m) => m.role !== 'client') ?? [], [members.data])
}
