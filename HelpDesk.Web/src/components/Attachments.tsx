import { useRef, useState, type ChangeEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { Attachment, DownloadTarget, UploadTarget } from '../api/types'
import { ALLOWED_TYPES, MAX_FILE_SIZE, formatSize } from '../lib/files'
import { formatDate } from '../lib/labels'
import { ErrorBox } from './ErrorBox'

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
    <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
      <div className="flex items-center justify-between">
        <h2 className="font-semibold">Вложения</h2>
        {canUpload && (
          <>
            <input ref={fileInput} type="file" accept={ALLOWED_TYPES.join(',')} onChange={onPick} className="hidden" />
            <button
              onClick={() => fileInput.current?.click()}
              disabled={upload.isPending}
              className="rounded-md border border-slate-300 px-3 py-1 text-sm hover:bg-slate-100 disabled:opacity-50"
            >
              {upload.isPending ? 'Загрузка…' : 'Прикрепить файл'}
            </button>
          </>
        )}
      </div>

      {localError && <div className="mt-3 rounded-md bg-red-50 p-3 text-sm text-red-700">{localError}</div>}
      <div className="mt-3 space-y-2">
        <ErrorBox error={upload.error} />
        <ErrorBox error={download.error} />
      </div>

      {list.data?.length === 0 && <p className="mt-3 text-sm text-slate-500">Файлов пока нет</p>}
      <ul className="mt-3 divide-y divide-slate-100">
        {list.data?.map((a) => (
          <li key={a.id} className="flex items-center justify-between gap-3 py-2 text-sm">
            <button
              onClick={() => download.mutate(a)}
              className="min-w-0 truncate text-left text-indigo-600 hover:underline"
              title={a.fileName}
            >
              {a.fileName}
            </button>
            <span className="shrink-0 text-xs text-slate-500">
              {formatSize(a.size)} · {formatDate(a.createdAt)}
            </span>
          </li>
        ))}
      </ul>
    </div>
  )
}