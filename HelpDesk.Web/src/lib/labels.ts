import type { Role, TicketPriority, TicketStatus } from '../api/types'

export const roleLabel: Record<Role, string> = {
  admin: 'Администратор',
  agent: 'Агент',
  client: 'Клиент',
}

export const statusLabel: Record<TicketStatus, string> = {
  Open: 'Открыт',
  InProgress: 'В работе',
  Resolved: 'Решён',
  Closed: 'Закрыт',
}

export const priorityLabel: Record<TicketPriority, string> = {
  Low: 'Низкий',
  Normal: 'Обычный',
  High: 'Высокий',
  Urgent: 'Срочный',
}

// Порядок статусов в жизненном цикле тикета (для трека и определения «следующего» шага)
export const statusOrder: TicketStatus[] = ['Open', 'InProgress', 'Resolved', 'Closed']

// Приоритеты от низкого к высокому (для выпадающих списков)
export const priorityOrder: TicketPriority[] = ['Low', 'Normal', 'High', 'Urgent']

// Уровень приоритета от 1 до 4 (сколько полос заполнено в индикаторе)
export const priorityLevel: Record<TicketPriority, number> = { Low: 1, Normal: 2, High: 3, Urgent: 4 }

export function formatDate(iso: string) {
  return new Date(iso).toLocaleString('ru-RU', { dateStyle: 'short', timeStyle: 'short' })
}

// «5 мин назад», «вчера», затем дата: в списках важнее свежесть, чем точное время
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
