import { config } from '../config'

export class ApiError extends Error {
  readonly status: number
  readonly details: string[]

  constructor(status: number, message: string, details: string[] = []) {
    super(message)
    this.status = status
    this.details = details
  }
}

// Формат ответов нашего API (Result<T>)
type Envelope<T> = { code: number; isSuccess: boolean; message?: string; value?: T; errors?: string[] }

const fallbackMessages: Record<number, string> = {
  401: 'Требуется вход',
  403: 'Недостаточно прав',
  404: 'Не найдено',
}

function toApiError(status: number, body: unknown): ApiError {
  if (body && typeof body === 'object') {
    const b = body as Record<string, unknown>

    // Ошибки валидации (ProblemDetails): { title, errors: { Поле: ["сообщение"] } }
    if (b.errors && !Array.isArray(b.errors) && typeof b.errors === 'object') {
      const details = Object.values(b.errors as Record<string, string[]>).flat()
      return new ApiError(status, (b.title as string) ?? 'Ошибка проверки данных', details)
    }

    // Бизнес-ошибки (наш Result): { message, errors? }
    const message = (b.message as string | undefined) ?? (b.title as string | undefined)
    if (message) {
      return new ApiError(status, message, Array.isArray(b.errors) ? (b.errors as string[]) : [])
    }
  }
  return new ApiError(status, fallbackMessages[status] ?? `Ошибка ${status}`)
}

export function createApi(token?: string, tenantId?: string | null) {
  async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
    const headers: Record<string, string> = { Accept: 'application/json' }
    if (token) headers.Authorization = `Bearer ${token}`
    if (tenantId) headers['X-Tenant-Id'] = tenantId
    if (body !== undefined) headers['Content-Type'] = 'application/json'

    const res = await fetch(config.apiUrl + path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    })

    const text = await res.text()
    let json: unknown = null
    try {
      json = text ? JSON.parse(text) : null
    } catch {
      // тело не JSON (например, пустой 403)
    }

    if (!res.ok) throw toApiError(res.status, json)
    return (json as Envelope<T> | null)?.value as T   // распаковываем Result<T>
  }

  return {
    get: <T>(path: string) => request<T>('GET', path),
    post: <T>(path: string, body: unknown = {}) => request<T>('POST', path, body),
    put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
    del: <T>(path: string) => request<T>('DELETE', path),
  }
}

export type Api = ReturnType<typeof createApi>