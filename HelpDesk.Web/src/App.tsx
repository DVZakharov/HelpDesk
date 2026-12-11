import { Navigate, NavLink, Route, Routes, useLocation } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from './api/ApiProvider'
import { useRole } from './api/useRole'
import type { MyTenant } from './api/types'
import { RequireAuth } from './auth/RequireAuth'
import { Avatar } from './components/Avatar'
import { Icon, LogoMark } from './components/Icons'
import { ErrorBoundary } from './components/ErrorBoundary'
import { NotificationBell } from './components/NotificationBell'
import { ThemeToggle } from './components/ThemeToggle'
import { roleLabel } from './lib/labels'
import { DashboardPage } from './pages/DashboardPage'
import { JoinPage } from './pages/JoinPage'
import { MembersPage } from './pages/MembersPage'
import { NewTicketPage } from './pages/NewTicketPage'
import { OrganizationsPage } from './pages/OrganizationsPage'
import { ProfilePage } from './pages/ProfilePage'
import { SettingsPage } from './pages/SettingsPage'
import { TenantGate } from './pages/TenantGate'
import { TicketPage } from './pages/TicketPage'
import { TicketsPage } from './pages/TicketsPage'

const navClass = ({ isActive }: { isActive: boolean }) =>
  `flex items-center gap-3 whitespace-nowrap rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
    isActive ? 'bg-white/12 text-white' : 'text-white/70 hover:bg-white/8 hover:text-white'
  }`

function Shell() {
  const auth = useAuth()
  const { api, tenantId, setTenantId } = useApi()
  const { role, isStaff } = useRole()
  const name = auth.user?.profile.name ?? auth.user?.profile.preferred_username
  const location = useLocation()

  const tenants = useQuery({
    queryKey: ['tenants', 'mine'],
    queryFn: () => api.get<MyTenant[]>('/api/tenants/mine'),
  })

  return (
    <div className="min-h-screen lg:pl-64">
      <aside className="relative z-20 bg-sidebar text-white lg:fixed lg:inset-y-0 lg:left-0 lg:flex lg:w-64 lg:flex-col">
        <div className="flex items-center justify-between gap-3 px-4 pb-2 pt-4 lg:px-5 lg:pt-5">
          <div className="flex items-center gap-2.5">
            <LogoMark onDark />
            <span className="text-lg font-semibold tracking-tight">HelpDesk</span>
          </div>
          <div className="flex items-center gap-1">
            <NotificationBell />
            <ThemeToggle />
            <button
              onClick={() => void auth.signoutRedirect()}
              aria-label="Выйти"
              title="Выйти"
              className="grid h-9 w-9 place-items-center rounded-lg text-white/80 transition-colors hover:bg-white/10 hover:text-white lg:hidden"
            >
              <Icon name="logout" />
            </button>
          </div>
        </div>

        <div className="px-4 pb-3 pt-2 lg:px-5">
          <label className="sr-only" htmlFor="tenant-switch">
            Организация
          </label>
          <select
            id="tenant-switch"
            value={tenantId ?? ''}
            onChange={(e) => setTenantId(e.target.value)}
            className="h-9 w-full rounded-lg border border-white/15 bg-white/10 px-3 text-sm font-medium text-white focus:border-white/40 focus:outline-none [&>option]:text-ink"
          >
            {tenants.data?.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </div>

        <nav className="flex gap-1 overflow-x-auto px-3 pb-3 lg:flex-1 lg:flex-col lg:overflow-visible lg:pb-0 lg:pt-1">
          <NavLink to="/tickets" className={navClass}>
            <Icon name="tickets" />
            Тикеты
          </NavLink>
          {isStaff && (
            <NavLink to="/dashboard" className={navClass}>
              <Icon name="chart" />
              Дашборд
            </NavLink>
          )}
          {isStaff && (
            <NavLink to="/members" className={navClass}>
              <Icon name="users" />
              Участники
            </NavLink>
          )}
          {role === 'admin' && (
            <NavLink to="/settings" className={navClass}>
              <Icon name="settings" />
              Настройки
            </NavLink>
          )}
          <NavLink to="/organizations" className={navClass}>
            <Icon name="building" />
            Организации
          </NavLink>
          <NavLink to="/profile" className={(s) => `${navClass(s)} lg:hidden`}>
            <Icon name="user" />
            Профиль
          </NavLink>
        </nav>

        <div className="hidden items-center gap-3 border-t border-white/10 px-5 py-4 lg:flex">
          <NavLink
            to="/profile"
            title="Профиль"
            className={({ isActive }) =>
              `-m-1.5 flex min-w-0 flex-1 items-center gap-3 rounded-lg p-1.5 transition-colors ${
                isActive ? 'bg-white/12' : 'hover:bg-white/8'
              }`
            }
          >
            <Avatar name={name} title={false} />
            <div className="min-w-0 flex-1 leading-tight">
              <div className="truncate text-sm font-medium">{name}</div>
              {role && <div className="text-xs text-white/60">{roleLabel[role]}</div>}
            </div>
          </NavLink>
          <button
            onClick={() => void auth.signoutRedirect()}
            aria-label="Выйти"
            title="Выйти"
            className="grid h-9 w-9 place-items-center rounded-lg text-white/70 transition-colors hover:bg-white/10 hover:text-white"
          >
            <Icon name="logout" />
          </button>
        </div>
      </aside>

      <main className="mx-auto max-w-5xl px-4 py-6 lg:px-10 lg:py-9">
        <ErrorBoundary resetKey={location.pathname}>
          <Routes>
            <Route path="/" element={<Navigate to="/tickets" replace />} />
            <Route path="/tickets" element={<TicketsPage />} />
            <Route path="/tickets/new" element={<NewTicketPage />} />
            <Route path="/tickets/:id" element={<TicketPage />} />
            <Route path="/dashboard" element={<DashboardPage />} />
            <Route path="/members" element={<MembersPage />} />
            <Route path="/organizations" element={<OrganizationsPage />} />
            <Route path="/settings" element={<SettingsPage />} />
            <Route path="/profile" element={<ProfilePage />} />
            <Route path="/join/:code" element={<JoinPage />} />
            <Route path="*" element={<Navigate to="/tickets" replace />} />
          </Routes>
        </ErrorBoundary>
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