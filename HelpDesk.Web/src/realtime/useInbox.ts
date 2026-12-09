import { useEffect, useRef } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import type { AppNotification } from '../api/types'
import { createHub, startHub } from './hub'

export function useInbox() {
  const { tenantId } = useApi()
  const auth = useAuth()
  const queryClient = useQueryClient()

  const tokenRef = useRef<string | undefined>(undefined)
  useEffect(() => {
    tokenRef.current = auth.user?.access_token
  }, [auth.user?.access_token])

  useEffect(() => {
    if (!tenantId) return

    const conn = createHub(() => tokenRef.current)
    let disposed = false

    conn.on('notification', (n: AppNotification) => {
      void queryClient.invalidateQueries({ queryKey: ['notifications', tenantId] })
      void queryClient.invalidateQueries({ queryKey: ['tickets'] })

      if (n.type === 'role-changed') {
        void queryClient.invalidateQueries({ queryKey: ['whoami', tenantId] })
        void queryClient.invalidateQueries({ queryKey: ['members', tenantId] })
        void queryClient.invalidateQueries({ queryKey: ['tenants', 'mine'] })
      }
    })

    conn.on('membershipRemoved', () => {
      void queryClient.invalidateQueries({ queryKey: ['tenants', 'mine'] })
    })

    const join = async () => {
      const ok = await conn.invoke<boolean>('JoinInbox', tenantId)
      if (!ok && !disposed) console.warn('Нет доступа к уведомлениям организации')
    }

    conn.onreconnected(() => {
      void join()
      void queryClient.invalidateQueries({ queryKey: ['notifications', tenantId] })
      void queryClient.invalidateQueries({ queryKey: ['tickets'] })
      void queryClient.invalidateQueries({ queryKey: ['whoami', tenantId] })
    })

    const stop = startHub(conn, join)

    return () => {
      disposed = true
      stop()
    }
  }, [tenantId, queryClient])
}
