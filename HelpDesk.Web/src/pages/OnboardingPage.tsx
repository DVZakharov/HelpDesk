import { useState, type FormEvent } from 'react'
import { useMatch } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import type { JoinedTenant, TenantCreated } from '../api/types'
import { ErrorBox } from '../components/ErrorBox'

const input = 'mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none'
const button = 'w-full rounded-md bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-500 disabled:opacity-50'
const card = 'space-y-4 rounded-xl border border-slate-200 bg-white p-6 shadow-sm'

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
    <form onSubmit={submit} className={card}>
      <h2 className="font-semibold">Создать организацию</h2>
      <label className="block text-sm">
        Название
        <input className={input} value={name} onChange={(e) => setName(e.target.value)} placeholder="Acme Corp" />
      </label>
      <label className="block text-sm">
        Короткое имя (латиницей, цифры и дефисы)
        <input
          className={input}
          value={slug}
          onChange={(e) => setSlug(e.target.value.toLowerCase())}
          placeholder="acme"
        />
      </label>
      <ErrorBox error={create.error} />
      <button className={button} disabled={create.isPending}>Создать</button>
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
    <form onSubmit={submit} className={card}>
      <h2 className="font-semibold">Присоединиться по приглашению</h2>
      <label className="block text-sm">
        Код приглашения
        <input className={input} value={code} onChange={(e) => setCode(e.target.value)} />
      </label>
      <ErrorBox error={join.error} />
      <button className={button} disabled={join.isPending || !code.trim()}>Принять приглашение</button>
    </form>
  )
}

// Показывается, когда у пользователя нет ни одной организации
export function OnboardingPage({ onDone }: FormProps) {
  const match = useMatch('/join/:code') // если пришли по ссылке-приглашению, код подставится сам

  return (
    <div className="grid min-h-screen place-items-center p-6">
      <div className="w-full max-w-md space-y-6">
        <h1 className="text-center text-xl font-semibold">Добро пожаловать в HelpDesk</h1>
        <CreateTenantForm onDone={onDone} />
        <JoinTenantForm onDone={onDone} initialCode={match?.params.code} />
      </div>
    </div>
  )
}