import { useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { CountItem, DashboardData, DayPoint, TicketPriority, TicketStatus } from '../api/types'
import { ErrorBox } from '../components/ErrorBox'
import { priorityLabel, statusLabel } from '../lib/labels'

const PERIODS = [7, 30, 90]

// Часовой пояс браузера: сервер группирует тикеты по дням в нём, а не в UTC
const utcOffsetMinutes = -new Date().getTimezoneOffset()

const statusBar: Record<TicketStatus, string> = {
  Open: 'bg-blue-500',
  InProgress: 'bg-amber-500',
  Resolved: 'bg-green-500',
  Closed: 'bg-slate-400',
}
const priorityBar: Record<TicketPriority, string> = {
  Low: 'bg-slate-400',
  Normal: 'bg-sky-500',
  High: 'bg-orange-500',
  Urgent: 'bg-red-500',
}

function formatHours(hours: number | null) {
  if (hours === null) return '—'
  if (hours < 1) return `${Math.max(1, Math.round(hours * 60))} мин`
  if (hours < 48) return `${hours.toFixed(1)} ч`
  return `${(hours / 24).toFixed(1)} дн`
}

function shortDate(iso: string) {
  return new Date(`${iso}T00:00:00`).toLocaleDateString('ru-RU', { day: '2-digit', month: '2-digit' })
}

function StatCard({ label, value, hint }: { label: string; value: string | number; hint?: string }) {
  return (
    <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
      <div className="text-xs text-slate-500">{label}</div>
      <div className="mt-1 text-2xl font-semibold">{value}</div>
      {hint && <div className="mt-0.5 text-xs text-slate-400">{hint}</div>}
    </div>
  )
}

type BarListProps = { title: string; items: CountItem[]; label: (key: string) => string; color: (key: string) => string }

function BarList({ title, items, label, color }: BarListProps) {
  const max = Math.max(1, ...items.map((i) => i.count))
  return (
    <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
      <h2 className="mb-3 text-sm font-semibold">{title}</h2>
      <ul className="space-y-2">
        {items.map((i) => (
          <li key={i.key} className="text-sm">
            <div className="flex justify-between">
              <span className="text-slate-600">{label(i.key)}</span>
              <span className="font-medium">{i.count}</span>
            </div>
            <div className="mt-1 h-2 rounded-full bg-slate-100">
              <div className={`h-2 rounded-full ${color(i.key)}`} style={{ width: `${(i.count / max) * 100}%` }} />
            </div>
          </li>
        ))}
      </ul>
    </div>
  )
}

function DailyChart({ points }: { points: DayPoint[] }) {
  const max = Math.max(1, ...points.flatMap((p) => [p.created, p.resolved]))
  const height = (n: number) => (n === 0 ? 0 : Math.max(3, Math.round((n / max) * 96)))

  return (
    <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-sm font-semibold">Динамика по дням</h2>
        <div className="flex items-center gap-4 text-xs text-slate-500">
          <span className="flex items-center gap-1">
            <span className="inline-block h-2 w-2 rounded-sm bg-indigo-500" /> создано
          </span>
          <span className="flex items-center gap-1">
            <span className="inline-block h-2 w-2 rounded-sm bg-green-500" /> решено
          </span>
        </div>
      </div>

      <div className="flex h-28 items-end gap-0.5">
        {points.map((p) => (
          <div
            key={p.date}
            title={`${shortDate(p.date)}: создано ${p.created}, решено ${p.resolved}`}
            className="flex h-full flex-1 items-end justify-center gap-px"
          >
            <div className="w-full max-w-2 rounded-t bg-indigo-500" style={{ height: height(p.created) }} />
            <div className="w-full max-w-2 rounded-t bg-green-500" style={{ height: height(p.resolved) }} />
          </div>
        ))}
      </div>

      <div className="mt-1 flex justify-between text-xs text-slate-400">
        <span>{shortDate(points[0].date)}</span>
        <span>{shortDate(points[points.length - 1].date)}</span>
      </div>
    </div>
  )
}

export function DashboardPage() {
  const { api, tenantId } = useApi()
  const { isStaff, isLoading } = useRole()
  const [days, setDays] = useState(30)

  const dashboard = useQuery({
    queryKey: ['dashboard', tenantId, days],
    queryFn: () => api.get<DashboardData>(`/api/dashboard?days=${days}&utcOffsetMinutes=${utcOffsetMinutes}`),
    enabled: isStaff,
    refetchInterval: 30_000, // данные обновляются сами
    placeholderData: keepPreviousData,
  })

  if (isLoading) return null
  if (!isStaff) {
    return <p className="text-sm text-slate-600">Дашборд доступен сотрудникам: агентам и администраторам.</p>
  }

  const d = dashboard.data

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-lg font-semibold">Дашборд</h1>
        <div className="flex items-center gap-1 rounded-lg border border-slate-200 bg-white p-1 text-sm">
          {PERIODS.map((p) => (
            <button
              key={p}
              onClick={() => setDays(p)}
              className={`rounded-md px-3 py-1 ${days === p ? 'bg-indigo-600 text-white' : 'text-slate-600 hover:bg-slate-100'}`}
            >
              {p} дн.
            </button>
          ))}
        </div>
      </div>

      <ErrorBox error={dashboard.error} />
      {dashboard.isPending && <p className="text-sm text-slate-500">Загрузка…</p>}

      {d && (
        <>
          <div className="grid grid-cols-2 gap-4 md:grid-cols-3 lg:grid-cols-6">
            <StatCard label="Всего тикетов" value={d.summary.total} />
            <StatCard label="В работе сейчас" value={d.summary.active} hint="открыт или в работе" />
            <StatCard label="Без исполнителя" value={d.summary.unassigned} hint="среди активных" />
            <StatCard label="Создано" value={d.summary.createdInPeriod} hint={`за ${days} дн.`} />
            <StatCard label="Решено" value={d.summary.resolvedInPeriod} hint={`за ${days} дн.`} />
            <StatCard label="Среднее время решения" value={formatHours(d.summary.avgResolutionHours)} hint={`за ${days} дн.`} />
          </div>

          <DailyChart points={d.daily} />

          <div className="grid gap-4 md:grid-cols-2">
            <BarList
              title="По статусам"
              items={d.byStatus}
              label={(k) => statusLabel[k as TicketStatus]}
              color={(k) => statusBar[k as TicketStatus]}
            />
            <BarList
              title="По приоритетам"
              items={d.byPriority}
              label={(k) => priorityLabel[k as TicketPriority]}
              color={(k) => priorityBar[k as TicketPriority]}
            />
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
            <h2 className="mb-3 text-sm font-semibold">Нагрузка по исполнителям</h2>
            {d.workload.length === 0 ? (
              <p className="text-sm text-slate-500">Назначенных тикетов пока нет</p>
            ) : (
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-left text-xs text-slate-500">
                    <th className="pb-2 font-normal">Исполнитель</th>
                    <th className="pb-2 text-right font-normal">В работе</th>
                    <th className="pb-2 text-right font-normal">Решено за {days} дн.</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {d.workload.map((w) => (
                    <tr key={w.userId ?? 'unassigned'}>
                      <td className={`py-2 ${w.userId ? '' : 'text-slate-500'}`}>{w.name}</td>
                      <td className="py-2 text-right font-medium">{w.active}</td>
                      <td className="py-2 text-right">{w.resolvedInPeriod}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
        </>
      )}
    </div>
  )
}