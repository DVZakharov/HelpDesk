import { useEffect, type ReactNode } from 'react'
import { hasAuthParams, useAuth } from 'react-oidc-context'
import { Splash } from '../components/Splash'
import { currentReturnPath } from '../lib/safePath'

export function RequireAuth({ children }: { children: ReactNode }) {
  const auth = useAuth()

  useEffect(() => {
    if (!hasAuthParams() && !auth.isAuthenticated && !auth.activeNavigator && !auth.isLoading) {
      void auth.signinRedirect({ state: currentReturnPath() })
    }
  }, [auth])

  // Кнопка «Назад» после входа возвращает на старый адрес обратного вызова (?code=…&state=…).
  // Одноразовое состояние входа уже использовано, и библиотека сообщает «No matching state».
  // Это не настоящая ошибка входа: пользователь, как правило, уже авторизован.
  const staleCallback = auth.error?.message.includes('No matching state') ?? false

  useEffect(() => {
    if (staleCallback) window.location.replace('/')
  }, [staleCallback])

  if (staleCallback) return <Splash title="Вход…" />

  if (auth.error) {
    return (
      <Splash
        title="Не удалось войти"
        text={auth.error.message}
        action={{
          label: 'Войти снова',
          // Полная перезагрузка без параметров сбрасывает ошибку; дальше либо откроется приложение,
          // либо сработает обычный переход на вход.
          onClick: () => window.location.replace('/'),
        }}
      />
    )
  }
  if (auth.isLoading || !auth.isAuthenticated) return <Splash title="Вход…" />
  return <>{children}</>
}