import { useCallback, useEffect, useRef, useState } from 'react'
import type { HubConnection } from '@microsoft/signalr'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { useInvalidateTicket } from '../api/useInvalidateTicket'
import { createHub, startHub } from './hub'

type TypingEvent = { ticketId: string; userId: string; name: string }

export function useTicketRealtime(ticketId: string | undefined) {
  const { tenantId } = useApi()
  const auth = useAuth()
  const invalidateTicket = useInvalidateTicket(ticketId)
  const [typingName, setTypingName] = useState<string | null>(null)

  const tokenRef = useRef<string | undefined>(undefined)
  useEffect(() => {
    tokenRef.current = auth.user?.access_token
  }, [auth.user?.access_token])

  const connRef = useRef<HubConnection | null>(null)
  const typingTimer = useRef<number | undefined>(undefined)
  const lastTypingSent = useRef(0)

  useEffect(() => {
    if (!tenantId || !ticketId) return

    const conn = createHub(() => tokenRef.current)
    connRef.current = conn
    let disposed = false

    const refresh = () => {
      setTypingName(null)
      invalidateTicket()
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

    conn.on('rejoinRequired', () => {
      void join()
      refresh()
    })

    conn.onreconnected(() => {
      void join()
      refresh()
    })

    const stop = startHub(conn, join)

    return () => {
      disposed = true
      window.clearTimeout(typingTimer.current)
      connRef.current = null
      stop()
    }
  }, [tenantId, ticketId, invalidateTicket])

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
