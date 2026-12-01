import { useState } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/hooks'
import { roleLabel, type InvitationCreated, type Member, type Role } from '../api/types'
import { ErrorBox } from '../components/ErrorBox'
import { formatDate } from '../lib/labels'

export function MembersPage() {
  const { api, tenantId } = useApi()
  const { role } = useRole()
  const [inviteRole, setInviteRole] = useState<Role>('client')
  const [copied, setCopied] = useState(false)

  const members = useQuery({
    queryKey: ['members', tenantId],
    queryFn: () => api.get<Member[]>('/api/members'),
  })

  const invite = useMutation({
    mutationFn: () => api.post<InvitationCreated>('/api/invitations', { role: inviteRole }),
    onSuccess: () => setCopied(false),
  })

  const link = invite.data ? `${window.location.origin}/join/${invite.data.code}` : null

  const copy = async () => {
    if (!link) return
    await navigator.clipboard.writeText(link)
    setCopied(true)
  }

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <h1 className="text-lg font-semibold">Участники организации</h1>

      <ErrorBox error={members.error} />
      <ul className="divide-y divide-slate-200 rounded-xl border border-slate-200 bg-white shadow-sm">
        {members.data?.map((m) => (
          <li key={m.userId} className="flex items-center justify-between p-4 text-sm">
            <span className="font-medium">{m.displayName}</span>
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs text-slate-600">{roleLabel[m.role]}</span>
          </li>
        ))}
      </ul>

      {role === 'admin' && (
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

          {link && invite.data && (
            <div className="space-y-2 rounded-md bg-slate-50 p-3 text-sm">
              <div className="break-all font-mono text-xs">{link}</div>
              <div className="flex items-center gap-3">
                <button onClick={() => void copy()} className="text-indigo-600 hover:underline">
                  {copied ? 'Скопировано' : 'Копировать ссылку'}
                </button>
                <span className="text-xs text-slate-500">действует до {formatDate(invite.data.expiresAt)}</span>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}