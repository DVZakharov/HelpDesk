import { useEffect, type ReactNode } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { MyTenant } from '../api/types'
import { AccountCorner } from '../components/AccountCorner'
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
        <div className="w-full max-w-sm space-y-3">
          <h1 className="text-center text-lg font-semibold">Выберите организацию</h1>
          {tenants.data.map((t) => (
            <button
              key={t.id}
              onClick={() => setTenantId(t.id)}
              className="w-full rounded-lg border border-slate-200 bg-white p-4 text-left shadow-sm hover:border-indigo-400"
            >
              <div className="font-medium">{t.name}</div>
              <div className="text-xs text-slate-500">{t.slug}</div>
            </button>
          ))}
        </div>
      </div>,
    )
  }

  return <>{children}</>
}