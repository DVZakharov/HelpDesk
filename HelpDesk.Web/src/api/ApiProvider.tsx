import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react'
import { useAuth } from 'react-oidc-context'
import { createApi, type Api } from './client'

type ApiContextValue = {
  api: Api
  tenantId: string | null
  setTenantId: (id: string | null) => void
}

const ApiContext = createContext<ApiContextValue | null>(null)
const STORAGE_KEY = 'helpdesk.tenantId'

// Даёт компонентам клиент API с токеном и выбранной организацией
export function ApiProvider({ children }: { children: ReactNode }) {
  const auth = useAuth()
  const token = auth.user?.access_token
  const [tenantId, setTenantIdState] = useState<string | null>(() => localStorage.getItem(STORAGE_KEY))

  const setTenantId = useCallback((id: string | null) => {
    if (id) localStorage.setItem(STORAGE_KEY, id)
    else localStorage.removeItem(STORAGE_KEY)
    setTenantIdState(id)
  }, [])

  const api = useMemo(() => createApi(token, tenantId), [token, tenantId])
  const value = useMemo(() => ({ api, tenantId, setTenantId }), [api, tenantId, setTenantId])

  return <ApiContext.Provider value={value}>{children}</ApiContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useApi() {
  const ctx = useContext(ApiContext)
  if (!ctx) throw new Error('useApi нужно вызывать внутри ApiProvider')
  return ctx
}