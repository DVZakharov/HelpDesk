import { useCallback } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { useApi } from './ApiProvider'

// Сбрасывает кэш списка тикетов и всего, что относится к одному тикету
// (сам тикет, комментарии, история, доступные статусы): после любого изменения и по событию из realtime
export function useInvalidateTicket(ticketId: string | undefined) {
  const queryClient = useQueryClient()
  const { tenantId } = useApi()

  return useCallback(() => {
    void queryClient.invalidateQueries({ queryKey: ['tickets'] })
    void queryClient.invalidateQueries({
      predicate: (q) => q.queryKey[1] === tenantId && q.queryKey[2] === ticketId,
    })
  }, [queryClient, tenantId, ticketId])
}
