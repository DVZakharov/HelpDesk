import type { AuthProviderProps } from 'react-oidc-context'
import { config } from '../config'

export const oidcConfig: AuthProviderProps = {
  authority: `${config.keycloakUrl}/realms/helpdesk`,
  client_id: 'helpdesk-web',
  redirect_uri: window.location.origin,
  post_logout_redirect_uri: window.location.origin,
  scope: 'openid profile email',
  automaticSilentRenew: true,   // токен обновляется сам, по refresh-токену
  // После возврата из Keycloak убираем code и state из адресной строки
  onSigninCallback: () => window.history.replaceState({}, document.title, window.location.pathname),
}