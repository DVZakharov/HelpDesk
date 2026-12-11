import { useQuery } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { MyTenant } from '../api/types'
import { Avatar } from '../components/Avatar'
import { config } from '../config'
import { roleLabel } from '../lib/labels'
import { useTheme, type ThemePreference } from '../lib/theme'

const themes: { value: ThemePreference; label: string; hint: string }[] = [
  { value: 'system', label: 'Как в системе', hint: 'Следует настройкам устройства' },
  { value: 'light', label: 'Светлая', hint: 'Всегда светлое оформление' },
  { value: 'dark', label: 'Тёмная', hint: 'Всегда тёмное оформление' },
]

export function ProfilePage() {
  const auth = useAuth()
  const { api, tenantId } = useApi()
  const { role } = useRole()
  const { preference, setPreference } = useTheme()

  const profile = auth.user?.profile
  const name = profile?.name ?? profile?.preferred_username ?? ''
  const email = profile?.email

  const tenants = useQuery({
    queryKey: ['tenants', 'mine'],
    queryFn: () => api.get<MyTenant[]>('/api/tenants/mine'),
  })

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <h1 className="page-title">Профиль</h1>

      <section className="panel flex flex-wrap items-center gap-4 p-5">
        <Avatar name={name} size="lg" title={false} />
        <div className="min-w-0 flex-1">
          <div className="truncate text-lg font-semibold">{name}</div>
          <div className="truncate text-sm text-muted">
            {email ?? profile?.preferred_username}
            {role && <span> · {roleLabel[role]}</span>}
          </div>
        </div>
        <a
          href={`${config.keycloakUrl}/realms/helpdesk/account`}
          target="_blank"
          rel="noopener noreferrer"
          className="btn-secondary"
        >
          Имя, почта и пароль
        </a>
      </section>

      <section className="panel space-y-3 p-5">
        <div>
          <h2 className="section-title">Оформление</h2>
          <p className="mt-1 text-sm text-muted">Выбор хранится в этом браузере.</p>
        </div>
        <div className="grid gap-2 sm:grid-cols-3" role="radiogroup" aria-label="Тема оформления">
          {themes.map((t) => {
            const on = preference === t.value
            return (
              <button
                key={t.value}
                type="button"
                role="radio"
                aria-checked={on}
                onClick={() => setPreference(t.value)}
                className={`rounded-lg border px-3 py-2.5 text-left transition-colors ${
                  on ? 'border-harbor bg-harbor/5 ring-1 ring-harbor' : 'border-line bg-surface hover:bg-wash'
                }`}
              >
                <div className="text-sm font-medium">{t.label}</div>
                <div className="mt-0.5 text-xs text-muted">{t.hint}</div>
              </button>
            )
          })}
        </div>
      </section>

      <section className="panel">
        <h2 className="section-title border-b border-line px-5 py-3">Мои организации</h2>
        <ul className="divide-y divide-line">
          {tenants.data?.map((t) => (
            <li key={t.id} className="flex items-center justify-between gap-3 px-5 py-3 text-sm">
              <span className="truncate font-medium">
                {t.name}
                {t.id === tenantId && <span className="ml-2 text-xs font-normal text-lagoon">текущая</span>}
              </span>
              <span className="shrink-0 text-muted">{roleLabel[t.role]}</span>
            </li>
          ))}
        </ul>
      </section>

      <button onClick={() => void auth.signoutRedirect()} className="btn-secondary">
        Выйти из аккаунта
      </button>
    </div>
  )
}
