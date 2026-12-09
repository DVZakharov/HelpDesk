import { Link, useParams } from 'react-router-dom'
import { useAuth } from 'react-oidc-context'
import { useRole } from '../api/useRole'
import { Attachments } from '../components/Attachments'
import { ErrorBox } from '../components/ErrorBox'
import { Icon } from '../components/Icons'
import { useTicketRealtime } from '../realtime/useTicketRealtime'
import { CommentThread } from './ticket/CommentThread'
import { StatusPanel } from './ticket/StatusPanel'
import { TicketHeader } from './ticket/TicketHeader'
import { TicketSidebar } from './ticket/TicketSidebar'
import { useAgents, useTicket, useTicketComments, useTicketHistory, useTransitions } from './ticket/ticketQueries'

// Страница тикета: загружает данные (все запросы идут параллельно) и раскладывает по блокам.
// Сами блоки и действия над тикетом лежат в ./ticket
export function TicketPage() {
  const { id } = useParams<{ id: string }>()
  const { isStaff } = useRole()
  const me = useAuth().user?.profile.sub

  // События тикета в реальном времени и индикатор «печатает…»
  const { typingName, notifyTyping } = useTicketRealtime(id)

  const ticket = useTicket(id)
  const transitions = useTransitions(id)
  const comments = useTicketComments(id)
  const history = useTicketHistory(id)
  const agents = useAgents(isStaff)

  if (ticket.isPending) return <div className="text-sm text-muted">Загрузка…</div>
  if (ticket.isError) {
    return (
      <div className="space-y-3">
        <ErrorBox error={ticket.error} />
        <Link to="/tickets" className="link text-sm">
          К списку тикетов
        </Link>
      </div>
    )
  }

  const t = ticket.data
  const closed = t.status === 'Closed'

  return (
    <div className="space-y-6">
      <Link to="/tickets" className="inline-flex items-center gap-1 text-sm text-muted transition-colors hover:text-ink">
        <Icon name="back" className="h-4 w-4" />
        {isStaff ? 'Все тикеты' : 'Мои тикеты'}
      </Link>

      <div className="grid gap-8 lg:grid-cols-[minmax(0,1fr)_17rem]">
        {/* Основная колонка: суть обращения, вложения и переписка */}
        <div className="min-w-0 space-y-6">
          <TicketHeader ticket={t} />
          <StatusPanel ticketId={t.id} status={t.status} nextStatuses={transitions.data ?? []} isStaff={isStaff} />

          <div className="panel p-5">
            <p className="whitespace-pre-wrap leading-relaxed">{t.description}</p>
          </div>

          {id && <Attachments ticketId={id} canUpload={!closed} />}

          <CommentThread
            ticketId={t.id}
            comments={comments}
            closed={closed}
            isStaff={isStaff}
            me={me}
            typingName={typingName}
            onTyping={notifyTyping}
          />
        </div>

        <TicketSidebar ticket={t} isStaff={isStaff} agents={agents} history={history.data} />
      </div>
    </div>
  )
}
