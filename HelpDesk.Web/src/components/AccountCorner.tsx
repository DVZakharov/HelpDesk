import { useAuth } from 'react-oidc-context'

// Имя пользователя и кнопка выхода для экранов без боковой панели (до выбора организации)
export function AccountCorner() {
  const auth = useAuth()
  const name = auth.user?.profile.name ?? auth.user?.profile.preferred_username

  return (
    <div className="fixed right-4 top-4 z-10 flex items-center gap-2 text-sm">
      {name && <span className="text-muted">{name}</span>}
      <button onClick={() => void auth.signoutRedirect()} className="btn-secondary btn-sm">
        Выйти
      </button>
    </div>
  )
}
