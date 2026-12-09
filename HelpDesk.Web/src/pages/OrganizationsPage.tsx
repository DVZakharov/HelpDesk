import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { useApi } from '../api/ApiProvider'
import type { MyTenant } from '../api/types'
import { roleLabel } from '../lib/labels'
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
    <div className="max-w-md space-y-6">
      <h1 className="page-title">Организации</h1>

      <ul className="panel divide-y divide-line">
        {tenants.data?.map((t) => (
          <li key={t.id} className="flex items-center justify-between gap-3 px-4 py-3">
            <div className="flex min-w-0 items-center gap-3">
              <span
                aria-hidden="true"
                className="grid h-9 w-9 shrink-0 place-items-center rounded-lg bg-harbor text-sm font-semibold text-white"
              >
                {t.name.trim().charAt(0).toUpperCase()}
              </span>
              <div className="min-w-0">
                <div className="truncate font-medium">{t.name}</div>
                <div className="text-xs text-muted">
                  {t.slug}, {roleLabel[t.role].toLowerCase()}
                </div>
              </div>
            </div>
            {t.id === tenantId ? (
              <span className="text-sm font-medium text-lagoon">Текущая</span>
            ) : (
              <button onClick={() => switchTo(t.id)} className="btn-secondary btn-sm">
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
