import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import {
  roleLabel,
  type InvitationCreated,
  type Member,
  type PendingInvitation,
  type Role,
} from '../api/types'
import { ErrorBox } from '../components/ErrorBox'
import { formatDate } from '../lib/labels'

export function MembersPage() {
  const { api, tenantId } = useApi()
  const { role } = useRole()
  const auth = useAuth()
  const me = auth.user?.profile.sub
  const queryClient = useQueryClient()
  const isAdmin = role === 'admin'

  const [inviteRole, setInviteRole] = useState<Role>('client')
  const [copiedId, setCopiedId] = useState<string | null>(null)

  const members = useQuery({
    queryKey: ['members', tenantId],
    queryFn: () => api.get<Member[]>('/api/members'),
  })

  // Действующие приглашения видит только администратор
  const invitations = useQuery({
    queryKey: ['invitations', tenantId],
    queryFn: () => api.get<PendingInvitation[]>('/api/invitations'),
    enabled: isAdmin,
  })

  const refreshMembers = () => queryClient.invalidateQueries({ queryKey: ['members', tenantId] })
  const refreshInvitations = () => queryClient.invalidateQueries({ queryKey: ['invitations', tenantId] })

  const changeRole = useMutation({
    mutationFn: (v: { userId: string; role: Role }) =>
      api.put<Member>(`/api/members/${v.userId}/role`, { role: v.role }),
    onSuccess: refreshMembers,
  })

  const removeMember = useMutation({
    mutationFn: (userId: string) => api.del<Member>(`/api/members/${userId}`),
    onSuccess: refreshMembers,
  })

  const invite = useMutation({
    mutationFn: () => api.post<InvitationCreated>('/api/invitations', { role: inviteRole }),
    onSuccess: refreshInvitations,
  })

  const revoke = useMutation({
    mutationFn: (id: string) => api.del<PendingInvitation>(`/api/invitations/${id}`),
    onSuccess: refreshInvitations,
  })

  const linkFor = (code: string) => `${window.location.origin}/join/${code}`

  const copy = async (code: string) => {
    await navigator.clipboard.writeText(linkFor(code))
    setCopiedId(code)
  }

  const confirmRemove = (m: Member) => {
    if (window.confirm(`Удалить «${m.displayName}» из организации?`)) removeMember.mutate(m.userId)
  }

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <h1 className="text-lg font-semibold">Участники организации</h1>

      <ErrorBox error={members.error} />
      <ErrorBox error={changeRole.error} />
      <ErrorBox error={removeMember.error} />

      <ul className="divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white shadow-sm">
        {members.data?.map((m) => {
          const itsMe = m.userId === me
          return (
            <li key={m.userId} className="flex flex-wrap items-center justify-between gap-3 p-4 text-sm">
              <span className="font-medium">
                {m.displayName}
                {itsMe && <span className="ml-2 text-xs font-normal text-slate-500">это вы</span>}
              </span>

              {isAdmin && !itsMe ? (
                <div className="flex items-center gap-2">
                  <select
                    value={m.role}
                    disabled={changeRole.isPending}
                    onChange={(e) => changeRole.mutate({ userId: m.userId, role: e.target.value as Role })}
                    className="rounded-md border border-slate-300 px-2 py-1"
                  >
                    {(Object.keys(roleLabel) as Role[]).map((r) => (
                      <option key={r} value={r}>
                        {roleLabel[r]}
                      </option>
                    ))}
                  </select>
                  <button
                    onClick={() => confirmRemove(m)}
                    disabled={removeMember.isPending}
                    className="rounded-md border border-red-200 px-3 py-1 text-red-600 hover:bg-red-50 disabled:opacity-50"
                  >
                    Удалить
                  </button>
                </div>
              ) : (
                <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs text-slate-600">
                  {roleLabel[m.role]}
                </span>
              )}
            </li>
          )
        })}
      </ul>

      {isAdmin && (
        <div className="space-y-4 rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
          <h2 className="font-semibold">Пригласить в организацию</h2>

          <div className="flex flex-wrap items-center gap-3 text-sm">
            <label className="flex items-center gap-2">
              Роль
              <select
                value={inviteRole}
                onChange={(e) => setInviteRole(e.target.value as Role)}
                className="rounded-md border border-slate-300 px-2 py-1.5"
              >
                {(Object.keys(roleLabel) as Role[]).map((r) => (
                  <option key={r} value={r}>
                    {roleLabel[r]}
                  </option>
                ))}
              </select>
            </label>
            <button
              onClick={() => invite.mutate()}
              disabled={invite.isPending}
              className="rounded-md bg-indigo-600 px-4 py-1.5 font-medium text-white hover:bg-indigo-500 disabled:opacity-50"
            >
              Создать приглашение
            </button>
          </div>

          <ErrorBox error={invite.error} />
          <ErrorBox error={revoke.error} />

          <div>
            <h3 className="mb-2 text-sm font-medium text-slate-700">Действующие приглашения</h3>
            {invitations.data?.length === 0 && <p className="text-sm text-slate-500">Нет действующих приглашений</p>}
            <ul className="divide-y divide-slate-100">
              {invitations.data?.map((i) => (
                <li key={i.id} className="flex flex-wrap items-center justify-between gap-3 py-2 text-sm">
                  <div>
                    <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs text-slate-600">
                      {roleLabel[i.role]}
                    </span>
                    <span className="ml-2 text-xs text-slate-500">действует до {formatDate(i.expiresAt)}</span>
                  </div>
                  <div className="flex items-center gap-3">
                    <button onClick={() => void copy(i.id)} className="text-indigo-600 hover:underline">
                      {copiedId === i.id ? 'Скопировано' : 'Копировать ссылку'}
                    </button>
                    <button
                      onClick={() => revoke.mutate(i.id)}
                      disabled={revoke.isPending}
                      className="text-red-600 hover:underline disabled:opacity-50"
                    >
                      Отозвать
                    </button>
                  </div>
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}
    </div>
  )
}