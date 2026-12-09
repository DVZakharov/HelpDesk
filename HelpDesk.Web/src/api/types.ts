export type Role = 'admin' | 'agent' | 'client'

export type MyTenant = { id: string; slug: string; name: string; role: Role }
export type TenantCreated = { id: string; slug: string; name: string }
export type JoinedTenant = { tenantId: string; slug: string; name: string; role: Role }
export type TenantWho = { tenantId: string; role: Role }

export type TicketStatus = 'Open' | 'InProgress' | 'Resolved' | 'Closed'
export type TicketPriority = 'Low' | 'Normal' | 'High' | 'Urgent'

export type Ticket = {
  id: string
  subject: string
  description: string
  status: TicketStatus
  priority: TicketPriority
  authorId: string
  authorName: string
  assigneeId: string | null
  assigneeName: string | null
  createdAt: string
  updatedAt: string
  resolvedAt: string | null
}

export type Paged<T> = { items: T[]; total: number; page: number; pageSize: number }

// Страница комментариев при курсорной пагинации: номера страницы нет.
// nextBefore: значение before для следующего запроса, null, если более ранних комментариев больше нет
export type CommentsPage = { items: TicketComment[]; total: number; pageSize: number; nextBefore: string | null }

export type TicketComment = {
  id: string
  ticketId: string
  authorId: string
  authorName: string
  text: string
  internal: boolean
  createdAt: string
}

export type Member = { userId: string; displayName: string; role: Role }

export type HistoryItem = {
  version: number
  at: string
  type: string
  actorId: string | null
  actorName: string
  text: string
}

export type CreatedTicket = { id: string }

export type Attachment = {
  id: string
  ticketId: string
  fileName: string
  contentType: string
  size: number
  uploadedBy: string
  uploaded: boolean
  createdAt: string
}
export type UploadTarget = { attachmentId: string; uploadUrl: string; expiresAt: string; contentType: string }
export type DownloadTarget = { url: string; expiresAt: string }
export type InvitationCreated = { code: string; expiresAt: string }
export type PendingInvitation = { id: string; role: Role; expiresAt: string }

export type AppNotification = {
  id: string
  userId: string
  type: string
  title: string
  ticketId: string | null
  read: boolean
  createdAt: string
}
export type NotificationList = { items: AppNotification[]; unread: number }

export type DashboardSummary = {
  total: number
  active: number
  unassigned: number
  createdInPeriod: number
  resolvedInPeriod: number
  avgResolutionHours: number | null
}
export type CountItem = { key: string; count: number }
export type AssigneeLoad = { userId: string | null; name: string; active: number; resolvedInPeriod: number }
export type DayPoint = { date: string; created: number; resolved: number }
export type DashboardData = {
  summary: DashboardSummary
  byStatus: CountItem[]
  byPriority: CountItem[]
  workload: AssigneeLoad[]
  daily: DayPoint[]
}