import { useRef, useState, type ChangeEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { Attachment, DownloadTarget, UploadTarget } from '../api/types'
import { ALLOWED_TYPES, MAX_FILE_SIZE, formatSize } from '../lib/files'
import { formatDate } from '../lib/labels'
import { ErrorBox } from './ErrorBox'
import { Icon } from './Icons'

export function Attachments({ ticketId, canUpload }: { ticketId: string; canUpload: boolean }) {
  const { api, tenantId } = useApi()
  const queryClient = useQueryClient()
  const fileInput = useRef<HTMLInputElement>(null)
  const [localError, setLocalError] = useState<string | null>(null)

  const list = useQuery({
    queryKey: ['attachments', tenantId, ticketId],
    queryFn: () => api.get<Attachment[]>(`/api/tickets/${ticketId}/attachments`),
  })

  const upload = useMutation({
    mutationFn: async (file: File) => {
      // 1. Просим у API временную ссылку для загрузки
      const target = await api.post<UploadTarget>(`/api/tickets/${ticketId}/attachments`, {
        fileName: file.name,
        contentType: file.type,
        size: file.size,
      })

      // 2. Отправляем файл прямо в хранилище
      let res: Response
      try {
        res = await fetch(target.uploadUrl, {
          method: 'PUT',
          headers: { 'Content-Type': target.contentType },
          body: file,
        })
      } catch {
        throw new Error(
          'Не удалось отправить файл в хранилище. Проверьте, что RustFS запущен и разрешает запросы с этого адреса (CORS).',
        )
      }
      if (!res.ok) throw new Error(`Хранилище отклонило файл (${res.status})`)

      // 3. Подтверждаем: API проверит файл в хранилище и добавит его к тикету
      return api.post<Attachment>(`/api/tickets/${ticketId}/attachments/${target.attachmentId}/complete`)
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['attachments', tenantId, ticketId] })
      void queryClient.invalidateQueries({ queryKey: ['history', tenantId, ticketId] })
    },
  })

  const download = useMutation({
    mutationFn: (a: Attachment) =>
      api.get<DownloadTarget>(`/api/tickets/${ticketId}/attachments/${a.id}/download`),
    onSuccess: (t) => {
      window.location.href = t.url // ссылка с Content-Disposition: attachment, страница не покидается
    },
  })

  const onPick = (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = '' // позволяет выбрать тот же файл ещё раз
    if (!file) return
    if (!ALLOWED_TYPES.includes(file.type)) {
      setLocalError('Разрешены файлы png, jpeg, gif, webp, pdf и txt')
      return
    }
    if (file.size > MAX_FILE_SIZE) {
      setLocalError('Размер файла не должен превышать 10 МБ')
      return
    }
    setLocalError(null)
    upload.mutate(file)
  }

  return (
    <section className="panel p-5" aria-labelledby="attachments-title">
      <div className="flex items-center justify-between gap-3">
        <h2 id="attachments-title" className="section-title">
          Вложения{list.data && list.data.length > 0 ? ` (${list.data.length})` : ''}
        </h2>
        {canUpload && (
          <>
            <input ref={fileInput} type="file" accept={ALLOWED_TYPES.join(',')} onChange={onPick} className="hidden" />
            <button onClick={() => fileInput.current?.click()} disabled={upload.isPending} className="btn-secondary btn-sm">
              <Icon name="clip" className="h-4 w-4" />
              {upload.isPending ? 'Загрузка…' : 'Прикрепить файл'}
            </button>
          </>
        )}
      </div>

      {localError && (
        <div role="alert" className="mt-3 rounded-lg border border-pr-urgent/25 bg-red-50 px-3 py-2 text-sm text-pr-urgent">
          {localError}
        </div>
      )}
      <div className="mt-3 space-y-2 empty:hidden">
        <ErrorBox error={upload.error} />
        <ErrorBox error={download.error} />
      </div>

      {list.data?.length === 0 && (
        <p className="mt-3 text-sm text-muted">Файлов пока нет. Подойдут png, jpeg, gif, webp, pdf и txt до 10 МБ.</p>
      )}
      <ul className="mt-3 divide-y divide-line">
        {list.data?.map((a) => (
          <li key={a.id} className="flex items-center justify-between gap-3 py-2 text-sm">
            <button
              onClick={() => download.mutate(a)}
              className="link flex min-w-0 items-center gap-2 text-left"
              title={a.fileName}
            >
              <Icon name="clip" className="h-4 w-4 shrink-0 text-muted" />
              <span className="truncate">{a.fileName}</span>
            </button>
            <span className="shrink-0 text-xs text-muted">
              {formatSize(a.size)}, {formatDate(a.createdAt)}
            </span>
          </li>
        ))}
      </ul>
    </section>
  )
}
