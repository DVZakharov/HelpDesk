import { useQuery } from '@tanstack/react-query'
import { useApi } from './ApiProvider'
import type { TenantWho } from './types'

export function useRole() {
  const { api, tenantId } = useApi()
  const who = useQuery({
    queryKey: ['whoami', tenantId],
    queryFn: () => api.get<TenantWho>('/api/tenant/whoami'),
    enabled: !!tenantId,
  })
  const role = who.data?.role
  return { role, isStaff: role === 'admin' || role === 'agent', isLoading: who.isPending }
}