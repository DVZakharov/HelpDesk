import { useEffect, type ReactNode } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { MyTenant } from '../api/types'
import { AccountCorner } from '../components/AccountCorner'
import { LogoMark } from '../components/Icons'
import { Splash } from '../components/Splash'
import { OnboardingPage } from './OnboardingPage'

// Не пускает дальше, пока не выбрана организация.
// На всех экранах «ворот» показываем имя и кнопку выхода, потому что шапки приложения здесь ещё нет.
export function TenantGate({ children }: { children: ReactNode }) {
  const { api, tenantId, setTenantId } = useApi()
  const navigate = useNavigate()

  const tenants = useQuery({
    queryKey: ['tenants', 'mine'],
    queryFn: () => api.get<MyTenant[]>('/api/tenants/mine'),
  })

  // Одна организация выбирается сама; сохранённая, но недоступная, сбрасывается
  useEffect(() => {
    if (!tenants.data) return
    const ids = tenants.data.map((t) => t.id)
    if (tenantId && ids.includes(tenantId)) return
    setTenantId(ids.length === 1 ? ids[0] : null)
  }, [tenants.data, tenantId, setTenantId])

  const withAccount = (screen: ReactNode) => (
    <>
      <AccountCorner />
      {screen}
    </>
  )

  if (tenants.isPending) return withAccount(<Splash title="Загрузка…" />)
  if (tenants.isError) {
    return withAccount(
      <Splash
        title="Не удалось загрузить организации"
        text={tenants.error.message}
        action={{ label: 'Повторить', onClick: () => void tenants.refetch() }}
      />,
    )
  }

  if (tenants.data.length === 0) {
    return withAccount(
      <OnboardingPage
        onDone={(id) => {
          setTenantId(id)
          navigate('/tickets')
        }}
      />,
    )
  }

  const selected = tenantId && tenants.data.some((t) => t.id === tenantId)
  if (!selected) {
    if (tenants.data.length === 1) return withAccount(<Splash title="Загрузка…" />)
    return withAccount(
      <div className="grid min-h-screen place-items-center p-6">
        <div className="w-full max-w-sm space-y-4">
          <div className="flex flex-col items-center text-center">
            <LogoMark className="mb-4 h-11 w-11" />
            <h1 className="text-2xl font-semibold tracking-tight">Выберите организацию</h1>
            <p className="mt-1.5 text-sm text-muted">Переключиться можно в любой момент в меню слева.</p>
          </div>
          <ul className="panel divide-y divide-line overflow-hidden">
            {tenants.data.map((t) => (
              <li key={t.id}>
                <button
                  onClick={() => setTenantId(t.id)}
                  className="flex w-full items-center gap-3 px-4 py-3 text-left transition-colors hover:bg-paper"
                >
                  <span
                    aria-hidden="true"
                    className="grid h-9 w-9 shrink-0 place-items-center rounded-lg bg-harbor text-sm font-semibold text-white"
                  >
                    {t.name.trim().charAt(0).toUpperCase()}
                  </span>
                  <span>
                    <span className="block font-medium">{t.name}</span>
                    <span className="block text-xs text-muted">{t.slug}</span>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </div>
      </div>,
    )
  }

  return <>{children}</>
}