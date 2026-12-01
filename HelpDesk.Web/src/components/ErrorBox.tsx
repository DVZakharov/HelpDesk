import { ApiError } from '../api/client'

export function ErrorBox({ error }: { error: unknown }) {
  if (!error) return null
  const message = error instanceof Error ? error.message : 'Неизвестная ошибка'
  const details = error instanceof ApiError ? error.details : []

  return (
    <div className="rounded-md bg-red-50 p-3 text-sm text-red-700">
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