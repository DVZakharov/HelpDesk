import type { AuthProviderProps } from 'react-oidc-context'
import type { User } from 'oidc-client-ts'
import { config } from '../config'
import { safeReturnPath } from '../lib/safePath'

export const oidcConfig: AuthProviderProps = {
  authority: `${config.keycloakUrl}/realms/helpdesk`,
  client_id: 'helpdesk-web',
  redirect_uri: window.location.origin,
  post_logout_redirect_uri: window.location.origin,
  scope: 'openid profile email',
  automaticSilentRenew: true, // токен обновляется сам, по refresh-токену

  // После возврата из Keycloak попадаем на ту страницу, откуда пользователь пришёл
  // (например, на ссылку-приглашение), а code и state убираем из адресной строки
  onSigninCallback: (user) => {
    const target = safeReturnPath((user as User | undefined)?.state)
    if (target !== '/') {
      window.location.replace(target) // полная перезагрузка: сессия подхватится из sessionStorage
    } else {
      window.history.replaceState({}, document.title, window.location.pathname)
    }
  },
}