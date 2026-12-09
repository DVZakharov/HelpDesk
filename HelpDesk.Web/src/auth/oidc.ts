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
  automaticSilentRenew: true,

  onSigninCallback: (user) => {
    const target = safeReturnPath((user as User | undefined)?.state)
    if (target !== '/') {
      window.location.replace(target)
    } else {
      window.history.replaceState({}, document.title, window.location.pathname)
    }
  },
}