import { useState, type FormEvent } from 'react'
import { ErrorBox } from '../../components/ErrorBox'
import { useAddComment } from './ticketActions'

type Props = {
  ticketId: string
  isStaff: boolean
  onTyping: () => void
}

export function CommentForm({ ticketId, isStaff, onTyping }: Props) {
  const [text, setText] = useState('')
  const [internal, setInternal] = useState(false)
  const addComment = useAddComment(ticketId)
  const noteMode = isStaff && internal

  const submit = (e: FormEvent) => {
    e.preventDefault()
    addComment.mutate(
      { text, internal },
      {
        onSuccess: () => {
          setText('')
          setInternal(false)
        },
      },
    )
  }

  return (
    <form
      onSubmit={submit}
      className={`space-y-3 rounded-xl border p-4 transition-colors ${
        noteMode ? 'border-note-line bg-note' : 'border-line bg-white'
      }`}
    >
      {isStaff && (
        <div className="inline-flex rounded-lg bg-black/5 p-0.5 text-sm" role="radiogroup" aria-label="Тип сообщения">
          {[
            { value: false, label: 'Ответ клиенту' },
            { value: true, label: 'Внутренняя заметка' },
          ].map((o) => (
            <button
              key={String(o.value)}
              type="button"
              role="radio"
              aria-checked={internal === o.value}
              onClick={() => setInternal(o.value)}
              className={`rounded-md px-3 py-1 font-medium transition-colors ${
                internal === o.value ? 'bg-white text-ink shadow-sm' : 'text-muted hover:text-ink'
              }`}
            >
              {o.label}
            </button>
          ))}
        </div>
      )}

      <textarea
        value={text}
        onChange={(e) => {
          setText(e.target.value)
          if (!internal) onTyping() // про внутренние заметки клиенту знать не нужно
        }}
        placeholder={noteMode ? 'Заметка для коллег: клиент её не увидит' : 'Напишите сообщение'}
        aria-label="Текст сообщения"
        className="field min-h-24"
        maxLength={5000}
      />
      <ErrorBox error={addComment.error} />
      <div className="flex justify-end">
        <button disabled={addComment.isPending || !text.trim()} className="btn-primary">
          {noteMode ? 'Добавить заметку' : 'Отправить'}
        </button>
      </div>
    </form>
  )
}
