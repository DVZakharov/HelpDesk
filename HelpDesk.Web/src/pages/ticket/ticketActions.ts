import { useMutation } from '@tanstack/react-query'
import { useApi } from '../../api/ApiProvider'
import { useInvalidateTicket } from '../../api/useInvalidateTicket'
import type { Ticket, TicketComment, TicketPriority, TicketStatus } from '../../api/types'

// Действия над тикетом. После каждого сбрасывается кэш тикета и списка, остальное доберёт realtime

export function useChangeStatus(id: string) {
  const { api } = useApi()
  const invalidate = useInvalidateTicket(id)
  return useMutation({
    mutationFn: (status: TicketStatus) => api.put<Ticket>(`/api/tickets/${id}/status`, { status }),
    onSuccess: invalidate,
  })
}

export function useAssign(id: string) {
  const { api } = useApi()
  const invalidate = useInvalidateTicket(id)
  return useMutation({
    mutationFn: (agentId: string) => api.put<Ticket>(`/api/tickets/${id}/assignee`, { agentId }),
    onSuccess: invalidate,
  })
}

export function useUnassign(id: string) {
  const { api } = useApi()
  const invalidate = useInvalidateTicket(id)
  return useMutation({
    mutationFn: () => api.del<Ticket>(`/api/tickets/${id}/assignee`),
    onSuccess: invalidate,
  })
}

export function useChangePriority(id: string) {
  const { api } = useApi()
  const invalidate = useInvalidateTicket(id)
  return useMutation({
    mutationFn: (priority: TicketPriority) => api.put<Ticket>(`/api/tickets/${id}/priority`, { priority }),
    onSuccess: invalidate,
  })
}

export function useAddComment(id: string) {
  const { api } = useApi()
  const invalidate = useInvalidateTicket(id)
  return useMutation({
    mutationFn: (comment: { text: string; internal: boolean }) =>
      api.post<TicketComment>(`/api/tickets/${id}/comments`, comment),
    onSuccess: invalidate,
  })
}
