import type { TicketPriority, TicketStatus } from '../api/types'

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

export const statusStyle: Record<TicketStatus, string> = {
  Open: 'bg-blue-50 text-blue-700',
  InProgress: 'bg-amber-50 text-amber-700',
  Resolved: 'bg-green-50 text-green-700',
  Closed: 'bg-slate-100 text-slate-600',
}

export const priorityStyle: Record<TicketPriority, string> = {
  Low: 'bg-slate-100 text-slate-600',
  Normal: 'bg-sky-50 text-sky-700',
  High: 'bg-orange-50 text-orange-700',
  Urgent: 'bg-red-50 text-red-700',
}

// Допустимые переходы статусов (те же правила, что на сервере)
export const transitions: Record<TicketStatus, TicketStatus[]> = {
  Open: ['InProgress', 'Closed'],
  InProgress: ['Open', 'Resolved', 'Closed'],
  Resolved: ['InProgress', 'Closed'],
  Closed: ['Open'],
}

export function formatDate(iso: string) {
  return new Date(iso).toLocaleString('ru-RU', { dateStyle: 'short', timeStyle: 'short' })
}