
import { useAuth } from 'react-oidc-context'

// Имя пользователя и кнопка выхода для экранов без шапки (до выбора организации)
export function AccountCorner() {
  const auth = useAuth()
  const name = auth.user?.profile.name ?? auth.user?.profile.preferred_username

  return (
    <div className="fixed right-4 top-4 z-10 flex items-center gap-3 text-sm">
      {name && <span className="text-slate-600">{name}</span>}
      <button
        onClick={() => void auth.signoutRedirect()}
        className="rounded-md border border-slate-300 bg-white px-3 py-1 hover:bg-slate-100"
      >
        Выйти
      </button>
    </div>
  )
}