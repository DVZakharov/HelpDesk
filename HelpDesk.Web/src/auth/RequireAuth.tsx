import { useEffect, type ReactNode } from 'react'
import { hasAuthParams, useAuth } from 'react-oidc-context'
import { Splash } from '../components/Splash'
import { currentReturnPath } from '../lib/safePath'

// Пока пользователь не вошёл, ничего не показываем и отправляем его на вход в Keycloak
export function RequireAuth({ children }: { children: ReactNode }) {
  const auth = useAuth()

  useEffect(() => {
    if (!hasAuthParams() && !auth.isAuthenticated && !auth.activeNavigator && !auth.isLoading) {
      // state запоминает адрес страницы, чтобы вернуть пользователя на неё после входа
      void auth.signinRedirect({ state: currentReturnPath() })
    }
  }, [auth])

  if (auth.error) {
    return (
      <Splash
        title="Не удалось войти"
        text={auth.error.message}
        action={{
          label: 'Войти снова',
          onClick: () => void auth.signinRedirect({ state: currentReturnPath() }),
        }}
      />
    )
  }
  if (auth.isLoading || !auth.isAuthenticated) return <Splash title="Вход…" />
  return <>{children}</>
}