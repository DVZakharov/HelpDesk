import type { TicketComment } from '../../api/types'
import { Avatar } from '../../components/Avatar'
import { Icon } from '../../components/Icons'
import { formatDate } from '../../lib/labels'
import { CommentForm } from './CommentForm'
import type { TicketComments } from './ticketQueries'

function CommentItem({ comment: c, mine }: { comment: TicketComment; mine: boolean }) {
  return (
    <li className="flex gap-3">
      <Avatar name={c.authorName} title={false} />
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-baseline gap-x-2">
          <span className="font-medium">{c.authorName}</span>
          {mine && <span className="text-xs text-muted">это вы</span>}
          <time dateTime={c.createdAt} className="text-xs text-muted">
            {formatDate(c.createdAt)}
          </time>
        </div>

        {c.internal ? (
          <div className="mt-1.5 rounded-lg border border-dashed border-note-line bg-note px-3 py-2">
            <div className="mb-1 flex items-center gap-1.5 text-xs font-medium text-[#7a5d00]">
              <Icon name="lock" className="h-3.5 w-3.5" />
              Внутренняя заметка, клиент её не видит
            </div>
            <div className="whitespace-pre-wrap leading-relaxed">{c.text}</div>
          </div>
        ) : (
          <div className="mt-1 whitespace-pre-wrap leading-relaxed">{c.text}</div>
        )}
      </div>
    </li>
  )
}

type Props = {
  ticketId: string
  comments: TicketComments
  closed: boolean
  isStaff: boolean
  me: string | undefined
  typingName: string | null
  onTyping: () => void
}

// Переписка: комментарии, «печатает…» и форма ответа
export function CommentThread({ ticketId, comments, closed, isStaff, me, typingName, onTyping }: Props) {
  const { query, items } = comments

  return (
    <section className="space-y-5" aria-labelledby="thread-title">
      <h2 id="thread-title" className="section-title">
        Переписка
      </h2>

      {query.hasNextPage && (
        <button
          onClick={() => void query.fetchNextPage()}
          disabled={query.isFetchingNextPage}
          className="btn-secondary btn-sm w-full"
        >
          {query.isFetchingNextPage ? 'Загрузка…' : 'Показать более ранние комментарии'}
        </button>
      )}

      {query.data && items.length === 0 && (
        <p className="text-sm text-muted">{closed ? 'Комментариев не было.' : 'Комментариев пока нет. Напишите первым.'}</p>
      )}

      <ol className="space-y-5">
        {items.map((c) => (
          <CommentItem key={c.id} comment={c} mine={c.authorId === me} />
        ))}
      </ol>

      {typingName && <p className="text-xs text-muted">{typingName} печатает…</p>}

      {closed ? (
        <p className="rounded-lg bg-wash px-4 py-3 text-sm text-muted">
          Тикет закрыт, писать в него нельзя. Чтобы продолжить, откройте его заново.
        </p>
      ) : (
        <CommentForm ticketId={ticketId} isStaff={isStaff} onTyping={onTyping} />
      )}
    </section>
  )
}
