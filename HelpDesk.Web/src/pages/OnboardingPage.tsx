import { useState, type FormEvent } from 'react'
import { useMatch } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { JoinedTenant, TenantCreated } from '../api/types'
import { ErrorBox } from '../components/ErrorBox'
import { LogoMark } from '../components/Icons'

type FormProps = { onDone: (tenantId: string) => void }

export function CreateTenantForm({ onDone }: FormProps) {
  const { api } = useApi()
  const queryClient = useQueryClient()
  const [name, setName] = useState('')
  const [slug, setSlug] = useState('')

  const create = useMutation({
    mutationFn: () => api.post<TenantCreated>('/api/tenants', { name, slug }),
    onSuccess: async (t) => {
      await queryClient.invalidateQueries({ queryKey: ['tenants', 'mine'] })
      onDone(t.id)
    },
  })

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate()
  }

  return (
    <form onSubmit={submit} className="panel space-y-4 p-6">
      <div>
        <h2 className="font-semibold">Создать организацию</h2>
        <p className="mt-1 text-sm text-muted">Вы станете её администратором и сможете приглашать коллег и клиентов.</p>
      </div>
      <div>
        <label htmlFor="org-name" className="text-sm font-medium">
          Название
        </label>
        <input id="org-name" className="field mt-1.5" value={name} onChange={(e) => setName(e.target.value)} placeholder="Acme Corp" />
      </div>
      <div>
        <label htmlFor="org-slug" className="text-sm font-medium">
          Короткое имя
        </label>
        <input
          id="org-slug"
          className="field mt-1.5"
          value={slug}
          onChange={(e) => setSlug(e.target.value.toLowerCase())}
          placeholder="acme"
        />
        <p className="mt-1 text-xs text-muted">Латиница, цифры и дефисы.</p>
      </div>
      <ErrorBox error={create.error} />
      <button className="btn-primary w-full" disabled={create.isPending}>
        Создать организацию
      </button>
    </form>
  )
}

export function JoinTenantForm({ onDone, initialCode = '' }: FormProps & { initialCode?: string }) {
  const { api } = useApi()
  const queryClient = useQueryClient()
  const [code, setCode] = useState(initialCode)

  const join = useMutation({
    mutationFn: () => api.post<JoinedTenant>(`/api/invitations/${code.trim()}/accept`),
    onSuccess: async (t) => {
      await queryClient.invalidateQueries({ queryKey: ['tenants', 'mine'] })
      onDone(t.tenantId)
    },
  })

  const submit = (e: FormEvent) => {
    e.preventDefault()
    join.mutate()
  }

  return (
    <form onSubmit={submit} className="panel space-y-4 p-6">
      <div>
        <h2 className="font-semibold">Присоединиться по приглашению</h2>
        <p className="mt-1 text-sm text-muted">Вставьте код из ссылки, которую вам прислали.</p>
      </div>
      <div>
        <label htmlFor="invite-code" className="text-sm font-medium">
          Код приглашения
        </label>
        <input id="invite-code" className="field mt-1.5" value={code} onChange={(e) => setCode(e.target.value)} />
      </div>
      <ErrorBox error={join.error} />
      <button className="btn-secondary w-full" disabled={join.isPending || !code.trim()}>
        Принять приглашение
      </button>
    </form>
  )
}

// Показывается, когда у пользователя нет ни одной организации
export function OnboardingPage({ onDone }: FormProps) {
  const match = useMatch('/join/:code') // если пришли по ссылке-приглашению, код подставится сам

  return (
    <div className="grid min-h-screen place-items-center p-6">
      <div className="w-full max-w-md space-y-6 py-10">
        <div className="flex flex-col items-center text-center">
          <LogoMark className="mb-4 h-11 w-11" />
          <h1 className="text-2xl font-semibold tracking-tight">Добро пожаловать в HelpDesk</h1>
          <p className="mt-2 text-sm text-muted">
            Чтобы начать, создайте организацию для своей команды или присоединитесь к существующей.
          </p>
        </div>
        <CreateTenantForm onDone={onDone} />
        <JoinTenantForm onDone={onDone} initialCode={match?.params.code} />
      </div>
    </div>
  )
}
