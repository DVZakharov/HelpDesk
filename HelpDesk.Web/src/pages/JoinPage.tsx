import { useNavigate, useParams } from 'react-router-dom'
import { useApi } from '../api/ApiProvider'
import { JoinTenantForm } from './OnboardingPage'

// Страница, на которую ведёт ссылка-приглашение: /join/<код>
export function JoinPage() {
  const { code } = useParams<{ code: string }>()
  const { setTenantId } = useApi()
  const navigate = useNavigate()

  return (
    <div className="mx-auto max-w-md space-y-4">
      <h1 className="text-lg font-semibold">Приглашение в организацию</h1>
      <JoinTenantForm
        initialCode={code}
        onDone={(id) => {
          setTenantId(id)
          navigate('/tickets')
        }}
      />
    </div>
  )
}