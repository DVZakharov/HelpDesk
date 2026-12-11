import type { Role, TicketPriority, TicketStatus } from '../api/types'

export const roleLabel: Record<Role, string> = {
  admin: 'Администратор',
  agent: 'Агент',
  client: 'Клиент',
}

export const statusLabel: Record<TicketStatus, string> = {
  Open: 'Открыт',
  InProgress: 'В работе',
  Waiting: 'Ожидает клиента',
  Resolved: 'Решён',
  Closed: 'Закрыт',
}

export const priorityLabel: Record<TicketPriority, string> = {
  Low: 'Низкий',
  Normal: 'Обычный',
  High: 'Высокий',
  Urgent: 'Срочный',
}

export const statusOrder: TicketStatus[] = ['Open', 'InProgress', 'Resolved', 'Closed']

/** Ожидание клиента — не отдельный этап жизненного цикла, а пауза внутри «В работе». */
export const lifecycleStatus = (s: TicketStatus): TicketStatus => (s === 'Waiting' ? 'InProgress' : s)

export const priorityOrder: TicketPriority[] = ['Low', 'Normal', 'High', 'Urgent']

export const priorityLevel: Record<TicketPriority, number> = { Low: 1, Normal: 2, High: 3, Urgent: 4 }

export function formatDate(iso: string) {
  return new Date(iso).toLocaleString('ru-RU', { dateStyle: 'short', timeStyle: 'short' })
}

export function formatRelative(iso: string) {
  const diff = Date.now() - new Date(iso).getTime()
  const min = Math.round(diff / 60_000)
  if (min < 1) return 'только что'
  if (min < 60) return `${min} мин назад`
  const hours = Math.round(min / 60)
  if (hours < 24) return `${hours} ч назад`
  const days = Math.round(hours / 24)
  if (days === 1) return 'вчера'
  if (days < 7) return `${days} дн. назад`
  return new Date(iso).toLocaleDateString('ru-RU', { day: 'numeric', month: 'short' })
}
