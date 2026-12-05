import { Navigate, NavLink, Route, Routes } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from './api/ApiProvider'
import { useRole } from './api/useRole'
import { roleLabel, type MyTenant } from './api/types'
import { RequireAuth } from './auth/RequireAuth'
import { NotificationBell } from './components/NotificationBell'
import { DashboardPage } from './pages/DashboardPage'
import { JoinPage } from './pages/JoinPage'
import { MembersPage } from './pages/MembersPage'
import { NewTicketPage } from './pages/NewTicketPage'
import { OrganizationsPage } from './pages/OrganizationsPage'
import { TenantGate } from './pages/TenantGate'
import { TicketPage } from './pages/TicketPage'
import { TicketsPage } from './pages/TicketsPage'

const navClass = ({ isActive }: { isActive: boolean }) =>
  isActive ? 'font-medium text-indigo-600' : 'text-slate-600 hover:text-indigo-600'

function Shell() {
  const auth = useAuth()
  const { api, tenantId, setTenantId } = useApi()
  const { role, isStaff } = useRole()

  const tenants = useQuery({
    queryKey: ['tenants', 'mine'],
    queryFn: () => api.get<MyTenant[]>('/api/tenants/mine'),
  })

  return (
    <div className="min-h-screen">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 px-4 py-3">
          <div className="flex items-center gap-6 text-sm">
            <span className="text-lg font-semibold text-indigo-600">HelpDesk</span>
            <NavLink to="/tickets" className={navClass}>
              Тикеты
            </NavLink>
            {isStaff && (
              <NavLink to="/dashboard" className={navClass}>
                Дашборд
              </NavLink>
            )}
            {isStaff && (
              <NavLink to="/members" className={navClass}>
                Участники
              </NavLink>
            )}
            <NavLink to="/organizations" className={navClass}>
              Организации
            </NavLink>
          </div>

          <div className="flex flex-wrap items-center gap-3 text-sm">
            <NotificationBell />
            <select
              value={tenantId ?? ''}
              onChange={(e) => setTenantId(e.target.value)}
              className="rounded-md border border-slate-300 px-2 py-1"
            >
              {tenants.data?.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.name}
                </option>
              ))}
            </select>

            {role && (
              <span className="rounded-full bg-indigo-50 px-2 py-0.5 text-xs text-indigo-700">{roleLabel[role]}</span>
            )}

            <span className="text-slate-600">{auth.user?.profile.name ?? auth.user?.profile.preferred_username}</span>
            <button
              onClick={() => void auth.signoutRedirect()}
              className="rounded-md border border-slate-300 px-3 py-1 hover:bg-slate-100"
            >
              Выйти
            </button>
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-6xl px-4 py-8">
        <Routes>
          <Route path="/" element={<Navigate to="/tickets" replace />} />
          <Route path="/tickets" element={<TicketsPage />} />
          <Route path="/tickets/new" element={<NewTicketPage />} />
          <Route path="/tickets/:id" element={<TicketPage />} />
          <Route path="/dashboard" element={<DashboardPage />} />
          <Route path="/members" element={<MembersPage />} />
          <Route path="/organizations" element={<OrganizationsPage />} />
          <Route path="/join/:code" element={<JoinPage />} />
          <Route path="*" element={<Navigate to="/tickets" replace />} />
        </Routes>
      </main>
    </div>
  )
}

export default function App() {
  return (
    <RequireAuth>
      <TenantGate>
        <Shell />
      </TenantGate>
    </RequireAuth>
  )
}