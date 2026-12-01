const trimSlash = (s: string) => s.replace(/\/+$/, '')

export const config = {
  // Значения подставляет AppHost; запасные нужны только для запуска без Aspire
  apiUrl: trimSlash(import.meta.env.VITE_API_URL ?? 'https://localhost:7285'),
  keycloakUrl: trimSlash(import.meta.env.VITE_KEYCLOAK_URL ?? 'https://localhost:8000'),
}