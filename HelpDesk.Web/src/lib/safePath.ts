// Принимает только путь внутри этого же сайта. Всё остальное (//evil.com, /\evil.com, https://…) заменяется на «/».
// Иначе адрес вида http://localhost:5173//evil.com после входа увёл бы пользователя на чужой сайт.
export function safeReturnPath(value: unknown): string {
  if (typeof value !== 'string' || !value.startsWith('/')) return '/'
  try {
    const url = new URL(value, window.location.origin)
    if (url.origin !== window.location.origin) return '/'
    return url.pathname + url.search + url.hash
  } catch {
    return '/'
  }
}

// Адрес текущей страницы, безопасный для возврата после входа
export function currentReturnPath(): string {
  return safeReturnPath(window.location.pathname + window.location.search)
}
