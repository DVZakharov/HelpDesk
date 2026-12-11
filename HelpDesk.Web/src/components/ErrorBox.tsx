import { ApiError } from '../api/client'

export function ErrorBox({ error }: { error: unknown }) {
  if (!error) return null
  const message = error instanceof Error ? error.message : 'Неизвестная ошибка'
  const details = error instanceof ApiError ? error.details : []

  return (
    <div role="alert" className="rounded-lg border border-pr-urgent/25 bg-pr-urgent/10 px-3 py-2 text-sm text-pr-urgent">
      {message}
      {details.length > 0 && (
        <ul className="mt-1 list-disc pl-5">
          {details.map((d) => (
            <li key={d}>{d}</li>
          ))}
        </ul>
      )}
    </div>
  )
}
