import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { useApi } from '../api/ApiProvider'
import { roleLabel, type MyTenant } from '../api/types'
import { CreateTenantForm, JoinTenantForm } from './OnboardingPage'

export function OrganizationsPage() {
  const { api, tenantId, setTenantId } = useApi()
  const navigate = useNavigate()
  const tenants = useQuery({
    queryKey: ['tenants', 'mine'],
    queryFn: () => api.get<MyTenant[]>('/api/tenants/mine'),
  })

  // После вступления или создания переключаемся на новую организацию и возвращаемся на главную
  const switchTo = (id: string) => {
    setTenantId(id)
    navigate('/')
  }

  return (
    <div className="mx-auto max-w-md space-y-6">
      <h1 className="text-lg font-semibold">Мои организации</h1>

      <ul className="divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white shadow-sm">
        {tenants.data?.map((t) => (
          <li key={t.id} className="flex items-center justify-between gap-3 p-4">
            <div>
              <div className="font-medium">{t.name}</div>
              <div className="text-xs text-slate-500">
                {t.slug} · {roleLabel[t.role]}
              </div>
            </div>
            {t.id === tenantId ? (
              <span className="text-xs text-indigo-600">Текущая</span>
            ) : (
              <button
                onClick={() => switchTo(t.id)}
                className="rounded-md border border-slate-300 px-3 py-1 text-sm hover:bg-slate-100"
              >
                Открыть
              </button>
            )}
          </li>
        ))}
      </ul>

      <JoinTenantForm onDone={switchTo} />
      <CreateTenantForm onDone={switchTo} />
    </div>
  )
}