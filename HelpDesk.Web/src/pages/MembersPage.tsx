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
import { Avatar } from '../components/Avatar'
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
    <div className="max-w-3xl space-y-8">
      <h1 className="page-title">Участники</h1>

      <ErrorBox error={members.error} />
      <ErrorBox error={changeRole.error} />
      <ErrorBox error={removeMember.error} />

      <ul className="panel divide-y divide-line">
        {members.data?.map((m) => {
          const itsMe = m.userId === me
          return (
            <li key={m.userId} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
              <span className="flex min-w-0 items-center gap-3">
                <Avatar name={m.displayName} title={false} />
                <span className="truncate font-medium">{m.displayName}</span>
                {itsMe && <span className="text-xs text-muted">это вы</span>}
              </span>

              {isAdmin && !itsMe ? (
                <div className="flex items-center gap-2">
                  <select
                    value={m.role}
                    disabled={changeRole.isPending}
                    onChange={(e) => changeRole.mutate({ userId: m.userId, role: e.target.value as Role })}
                    aria-label={`Роль: ${m.displayName}`}
                    className="field w-auto"
                  >
                    {(Object.keys(roleLabel) as Role[]).map((r) => (
                      <option key={r} value={r}>
                        {roleLabel[r]}
                      </option>
                    ))}
                  </select>
                  <button onClick={() => confirmRemove(m)} disabled={removeMember.isPending} className="btn-danger">
                    Удалить
                  </button>
                </div>
              ) : (
                <span className="text-sm text-muted">{roleLabel[m.role]}</span>
              )}
            </li>
          )
        })}
      </ul>

      {isAdmin && (
        <section className="space-y-4">
          <div>
            <h2 className="section-title">Пригласить в организацию</h2>
            <p className="mt-1 text-sm text-muted">
              Создайте ссылку и отправьте её человеку. Роль закрепляется за приглашением.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-3">
            <select
              value={inviteRole}
              onChange={(e) => setInviteRole(e.target.value as Role)}
              aria-label="Роль приглашённого"
              className="field w-auto"
            >
              {(Object.keys(roleLabel) as Role[]).map((r) => (
                <option key={r} value={r}>
                  {roleLabel[r]}
                </option>
              ))}
            </select>
            <button onClick={() => invite.mutate()} disabled={invite.isPending} className="btn-primary">
              Создать приглашение
            </button>
          </div>

          <ErrorBox error={invite.error} />
          <ErrorBox error={revoke.error} />

          <div className="panel">
            <h3 className="border-b border-line px-4 py-2.5 text-sm font-medium">Действующие приглашения</h3>
            {invitations.data?.length === 0 && <p className="px-4 py-4 text-sm text-muted">Действующих приглашений нет</p>}
            <ul className="divide-y divide-line">
              {invitations.data?.map((i) => (
                <li key={i.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-2.5 text-sm">
                  <div>
                    <span className="font-medium">{roleLabel[i.role]}</span>
                    <span className="ml-3 text-xs text-muted">действует до {formatDate(i.expiresAt)}</span>
                  </div>
                  <div className="flex items-center gap-4">
                    <button onClick={() => void copy(i.id)} className="link">
                      {copiedId === i.id ? 'Скопировано' : 'Копировать ссылку'}
                    </button>
                    <button
                      onClick={() => revoke.mutate(i.id)}
                      disabled={revoke.isPending}
                      className="text-pr-urgent underline-offset-2 hover:underline disabled:opacity-50"
                    >
                      Отозвать
                    </button>
                  </div>
                </li>
              ))}
            </ul>
          </div>
        </section>
      )}
    </div>
  )
}
