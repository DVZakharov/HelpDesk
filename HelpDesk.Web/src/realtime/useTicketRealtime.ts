import { useCallback, useEffect, useRef, useState } from 'react'
import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { config } from '../config'

type TypingEvent = { ticketId: string; userId: string; name: string }

// Подписка на события одного тикета: новые комментарии, смена статуса, вложения, «печатает…»
export function useTicketRealtime(ticketId: string | undefined) {
  const { tenantId } = useApi()
  const auth = useAuth()
  const queryClient = useQueryClient()
  const [typingName, setTypingName] = useState<string | null>(null)

  // Свежий токен для переподключений (он обновляется в фоне)
  const tokenRef = useRef<string | undefined>(undefined)
  useEffect(() => {
    tokenRef.current = auth.user?.access_token
  }, [auth.user?.access_token])

  const connRef = useRef<HubConnection | null>(null)
  const typingTimer = useRef<number | undefined>(undefined)
  const lastTypingSent = useRef(0)

  useEffect(() => {
    if (!tenantId || !ticketId) return

    const conn = new HubConnectionBuilder()
      .withUrl(`${config.apiUrl}/hubs/tickets`, { accessTokenFactory: () => tokenRef.current ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    connRef.current = conn
    let disposed = false

    const refresh = () => {
      setTypingName(null)
      void queryClient.invalidateQueries({ queryKey: ['tickets'] })
      void queryClient.invalidateQueries({
        predicate: (q) => q.queryKey[1] === tenantId && q.queryKey[2] === ticketId,
      })
    }

    conn.on('commentAdded', refresh)
    conn.on('ticketUpdated', refresh)
    conn.on('attachmentAdded', refresh)
    conn.on('typing', (e: TypingEvent) => {
      if (e.ticketId !== ticketId) return
      setTypingName(e.name)
      window.clearTimeout(typingTimer.current)
      typingTimer.current = window.setTimeout(() => setTypingName(null), 3000)
    })

    const join = async () => {
      const ok = await conn.invoke<boolean>('JoinTicket', tenantId, ticketId)
      if (!ok && !disposed) console.warn('Нет доступа к событиям тикета')
    }

    // После обрыва связи группы на сервере теряются, поэтому входим в тикет заново
    conn.onreconnected(() => {
      void join()
    })

    conn
      .start()
      .then(() => (disposed ? undefined : join()))
      .catch((err) => {
        if (!disposed) console.error('SignalR:', err)
      })

    return () => {
      disposed = true
      window.clearTimeout(typingTimer.current)
      connRef.current = null
      void conn.stop()
    }
  }, [tenantId, ticketId, queryClient])

  // «Печатает…»: не чаще раза в 2 секунды
  const notifyTyping = useCallback(() => {
    const conn = connRef.current
    if (!conn || !tenantId || !ticketId) return
    const now = Date.now()
    if (now - lastTypingSent.current < 2000) return
    lastTypingSent.current = now
    conn.invoke('Typing', tenantId, ticketId).catch(() => {})
  }, [tenantId, ticketId])

  return { typingName, notifyTyping }
}