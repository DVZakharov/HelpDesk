import { useEffect, useRef } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import type { AppNotification } from '../api/types'
import { config } from '../config'

// Личный канал пользователя в выбранной организации: уведомления приходят без обновления страницы
export function useInbox() {
  const { tenantId } = useApi()
  const auth = useAuth()
  const queryClient = useQueryClient()

  // Свежий токен для переподключений (он обновляется в фоне)
  const tokenRef = useRef<string | undefined>(undefined)
  useEffect(() => {
    tokenRef.current = auth.user?.access_token
  }, [auth.user?.access_token])

  useEffect(() => {
    if (!tenantId) return

    const conn = new HubConnectionBuilder()
      .withUrl(`${config.apiUrl}/hubs/tickets`, { accessTokenFactory: () => tokenRef.current ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    let disposed = false

    conn.on('notification', (n: AppNotification) => {
      void queryClient.invalidateQueries({ queryKey: ['notifications', tenantId] })
      void queryClient.invalidateQueries({ queryKey: ['tickets'] })

      // Смена роли: перечитываем права и списки
      if (n.type === 'role-changed') {
        void queryClient.invalidateQueries({ queryKey: ['whoami', tenantId] })
        void queryClient.invalidateQueries({ queryKey: ['members', tenantId] })
        void queryClient.invalidateQueries({ queryKey: ['tenants', 'mine'] })
      }
    })

    // Пользователя удалили из организации: перечитываем список, и приложение предложит выбрать другую
    conn.on('membershipRemoved', () => {
      void queryClient.invalidateQueries({ queryKey: ['tenants', 'mine'] })
    })

    const join = async () => {
      const ok = await conn.invoke<boolean>('JoinInbox', tenantId)
      if (!ok && !disposed) console.warn('Нет доступа к уведомлениям организации')
    }

    // После обрыва связи подписки на сервере теряются, поэтому входим заново
    conn.onreconnected(() => {
      void join()
    })

    conn
      .start()
      .then(() => (disposed ? undefined : join()))
      .catch((err) => {
        if (!disposed) console.error('SignalR (уведомления):', err)
      })

    return () => {
      disposed = true
      void conn.stop()
    }
  }, [tenantId, queryClient])
}