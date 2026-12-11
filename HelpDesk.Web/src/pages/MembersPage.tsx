import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from 'react-oidc-context'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { InvitationCreated, Member, PendingInvitation, Role } from '../api/types'
import { Avatar } from '../components/Avatar'
import { useConfirm } from '../components/Confirm'
import { EmptyState } from '../components/EmptyState'
import { ErrorBox } from '../components/ErrorBox'
import { formatDate, roleLabel } from '../lib/labels'

export function MembersPage() {
  const { api, tenantId } = useApi()
  const { role } = useRole()
  const auth = useAuth()
  const me = auth.user?.profile.sub
  const queryClient = useQueryClient()
  const confirm = useConfirm()
  const isAdmin = role === 'admin'

  const [inviteRole, setInviteRole] = useState<Role>('client')
  const [copiedId, setCopiedId] = useState<string | null>(null)

  const members = useQuery({
    queryKey: ['members', tenantId],
    queryFn: () => api.get<Member[]>('/api/members'),
  })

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

  const confirmRemove = async (m: Member) => {
    const ok = await confirm({
      title: `Удалить «${m.displayName}»?`,
      text: 'Участник потеряет доступ к организации, а назначенные ему тикеты останутся без исполнителя. Вернуть его можно только новым приглашением.',
      confirmLabel: 'Удалить',
      danger: true,
    })
    if (ok) removeMember.mutate(m.userId)
  }

  const roleHint: Record<Role, string> = {
    admin: 'Получит полный доступ: участники, настройки организации и дашборд.',
    agent: 'Сможет работать с тикетами всей организации, видеть дашборд и внутренние заметки.',
    client: 'Будет видеть только свои тикеты. Назначенные ему тикеты будут сняты, доступ к дашборду и заметкам пропадёт.',
  }

  const confirmRole = async (m: Member, next: Role) => {
    if (next === m.role) return
    const ok = await confirm({
      title: `Сделать «${m.displayName}»: ${roleLabel[next].toLowerCase()}?`,
      text: roleHint[next],
      confirmLabel: 'Изменить роль',
      danger: next === 'client',
    })
    if (ok) changeRole.mutate({ userId: m.userId, role: next })
  }

  const confirmRevoke = async (i: PendingInvitation) => {
    const ok = await confirm({
      title: 'Отозвать приглашение?',
      text: 'Ссылка перестанет работать, и по ней нельзя будет присоединиться.',
      confirmLabel: 'Отозвать',
      danger: true,
    })
    if (ok) revoke.mutate(i.id)
  }

  return (
    <div className="mx-auto max-w-3xl space-y-8">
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
                    onChange={(e) => void confirmRole(m, e.target.value as Role)}
                    aria-label={`Роль: ${m.displayName}`}
                    className="field w-auto"
                  >
                    {(Object.keys(roleLabel) as Role[]).map((r) => (
                      <option key={r} value={r}>
                        {roleLabel[r]}
                      </option>
                    ))}
                  </select>
                  <button onClick={() => void confirmRemove(m)} disabled={removeMember.isPending} className="btn-danger">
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

      {members.data?.length === 1 && (
        <div className="panel">
          <EmptyState
            compact
            icon="users"
            title="Вы пока одни в организации"
            text={
              isAdmin
                ? 'Пригласите коллег, чтобы они обрабатывали тикеты, и клиентов, чтобы они создавали обращения. Ссылку можно создать ниже.'
                : 'Когда администратор добавит других участников, они появятся здесь.'
            }
          />
        </div>
      )}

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
            {invitations.data?.length === 0 && (
              <EmptyState
                compact
                icon="inbox"
                title="Действующих приглашений нет"
                text="Выберите роль и нажмите «Создать приглашение»: ссылку можно отправить любым удобным способом."
              />
            )}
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
                      onClick={() => void confirmRevoke(i)}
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
