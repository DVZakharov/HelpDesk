import { useState } from 'react'
import { Link } from 'react-router-dom'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { CountItem, DashboardData, DayPoint, TicketPriority, TicketStatus } from '../api/types'
import { Avatar } from '../components/Avatar'
import { PriorityMark } from '../components/Badges'
import { EmptyState } from '../components/EmptyState'
import { ErrorBox } from '../components/ErrorBox'
import { priorityLabel, statusLabel } from '../lib/labels'
import { formatSpan } from '../lib/sla'

const PERIODS = [7, 30, 90]

const utcOffsetMinutes = -new Date().getTimezoneOffset()

const statusBar: Record<TicketStatus, string> = {
  Open: 'bg-st-open',
  InProgress: 'bg-st-progress',
  Waiting: 'bg-st-waiting',
  Resolved: 'bg-st-resolved',
  Closed: 'bg-st-closed',
}
const priorityBar: Record<TicketPriority, string> = {
  Low: 'bg-pr-low',
  Normal: 'bg-pr-normal',
  High: 'bg-pr-high',
  Urgent: 'bg-pr-urgent',
}

function formatHours(hours: number | null) {
  if (hours === null) return '—'
  if (hours < 1) return `${Math.max(1, Math.round(hours * 60))} мин`
  if (hours < 48) return `${hours.toFixed(1)} ч`
  return `${(hours / 24).toFixed(1)} дн`
}

function formatPercent(value: number | null) {
  return value === null ? '—' : `${value}%`
}

function shortDate(iso: string) {
  return new Date(`${iso}T00:00:00`).toLocaleDateString('ru-RU', { day: '2-digit', month: '2-digit' })
}

function Stat({ label, value, hint, alert }: { label: string; value: string | number; hint?: string; alert?: boolean }) {
  return (
    <div className="bg-surface px-4 py-4">
      <div className="text-sm text-muted">{label}</div>
      <div className={`mt-1 text-3xl font-semibold tabular-nums tracking-tight ${alert ? 'text-pr-urgent' : ''}`}>{value}</div>
      {hint && <div className="mt-0.5 text-xs text-muted">{hint}</div>}
    </div>
  )
}

type BarListProps = { title: string; items: CountItem[]; label: (key: string) => string; color: (key: string) => string }

function BarList({ title, items, label, color }: BarListProps) {
  const max = Math.max(1, ...items.map((i) => i.count))
  return (
    <section className="panel p-5">
      <h2 className="section-title mb-4">{title}</h2>
      <ul className="space-y-3">
        {items.map((i) => (
          <li key={i.key} className="text-sm">
            <div className="flex justify-between">
              <span>{label(i.key)}</span>
              <span className="font-medium tabular-nums">{i.count}</span>
            </div>
            <div className="mt-1.5 h-1.5 rounded-full bg-wash">
              <div className={`h-1.5 rounded-full ${color(i.key)}`} style={{ width: `${(i.count / max) * 100}%` }} />
            </div>
          </li>
        ))}
      </ul>
    </section>
  )
}

function DailyChart({ points }: { points: DayPoint[] }) {
  const max = Math.max(1, ...points.flatMap((p) => [p.created, p.resolved]))
  const height = (n: number) => (n === 0 ? 0 : Math.max(3, Math.round((n / max) * 112)))

  return (
    <section className="panel p-5">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h2 className="section-title">Динамика по дням</h2>
        <div className="flex items-center gap-4 text-xs text-muted">
          <span className="flex items-center gap-1.5">
            <span className="inline-block h-2.5 w-2.5 rounded-sm bg-harbor" /> создано
          </span>
          <span className="flex items-center gap-1.5">
            <span className="inline-block h-2.5 w-2.5 rounded-sm bg-st-resolved" /> решено
          </span>
        </div>
      </div>

      <div className="flex h-32 items-end gap-0.5 border-b border-line">
        {points.map((p, i) => {
          // Крайние колонки: подсказка выравнивается внутрь, чтобы не вылезать за панель
          const anchor =
            i < 3 ? 'left-0' : i >= points.length - 3 ? 'right-0' : 'left-1/2 -translate-x-1/2'
          return (
            <div
              key={p.date}
              tabIndex={0}
              aria-label={`${shortDate(p.date)}: создано ${p.created}, решено ${p.resolved}`}
              className="group relative flex h-full flex-1 items-end justify-center gap-px rounded-t-sm outline-none hover:bg-wash/70 focus-visible:bg-wash/70"
            >
              <div className="w-full max-w-2 rounded-t-sm bg-harbor" style={{ height: height(p.created) }} />
              <div className="w-full max-w-2 rounded-t-sm bg-st-resolved" style={{ height: height(p.resolved) }} />
              <div
                role="tooltip"
                className={`pointer-events-none absolute bottom-full z-10 mb-1 hidden whitespace-nowrap rounded-lg bg-ink px-2.5 py-1.5 text-xs text-paper shadow-lg group-hover:block group-focus-visible:block ${anchor}`}
              >
                <div className="font-medium">{shortDate(p.date)}</div>
                <div className="text-paper/80">создано: {p.created}</div>
                <div className="text-paper/80">решено: {p.resolved}</div>
              </div>
            </div>
          )
        })}
      </div>

      <div className="mt-1.5 flex justify-between text-xs text-muted">
        <span>{shortDate(points[0].date)}</span>
        <span>{shortDate(points[points.length - 1].date)}</span>
      </div>
    </section>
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
    refetchInterval: 30_000,
    placeholderData: keepPreviousData,
  })

  if (isLoading) return null
  if (!isStaff) {
    return <p className="text-sm text-muted">Дашборд доступен сотрудникам: агентам и администраторам.</p>
  }

  const d = dashboard.data

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="page-title">Дашборд</h1>
        <div className="inline-flex rounded-lg bg-wash p-0.5 text-sm" role="group" aria-label="Период">
          {PERIODS.map((p) => (
            <button
              key={p}
              aria-pressed={days === p}
              onClick={() => setDays(p)}
              className={`rounded-md px-3 py-1 font-medium transition-colors ${
                days === p ? 'bg-surface text-ink shadow-sm' : 'text-muted hover:text-ink'
              }`}
            >
              {p} дн.
            </button>
          ))}
        </div>
      </div>

      <ErrorBox error={dashboard.error} />
      {dashboard.isPending && <p className="text-sm text-muted">Загрузка…</p>}

      {d && d.summary.total === 0 && (
        <div className="panel">
          <EmptyState
            icon="chart"
            title="Данных для дашборда пока нет"
            text="Сводка, сроки SLA и нагрузка сотрудников появятся, когда в организации будут созданы тикеты."
            action={
              <Link to="/tickets/new" className="btn-primary">
                Создать тикет
              </Link>
            }
          />
        </div>
      )}

      {d && d.summary.total > 0 && (
        <>
          <div className="grid grid-cols-2 gap-px overflow-hidden rounded-xl border border-line bg-line md:grid-cols-3 lg:grid-cols-6">
            <Stat label="Всего тикетов" value={d.summary.total} />
            <Stat label="В работе сейчас" value={d.summary.active} hint={d.summary.waitingForClient > 0 ? `из них ждут клиента: ${d.summary.waitingForClient}` : 'открыт, в работе или ждёт клиента'} />
            <Stat label="Без исполнителя" value={d.summary.unassigned} hint="среди активных" alert={d.summary.unassigned > 0} />
            <Stat label="Создано" value={d.summary.createdInPeriod} hint={`за ${days} дн.`} />
            <Stat label="Решено" value={d.summary.resolvedInPeriod} hint={`за ${days} дн.`} />
            <Stat label="Время решения" value={formatHours(d.summary.avgResolutionHours)} hint={`в среднем за ${days} дн.`} />
          </div>

          <section className="space-y-3">
            <h2 className="section-title">Сроки обработки (SLA)</h2>
            <div className="grid grid-cols-2 gap-px overflow-hidden rounded-xl border border-line bg-line md:grid-cols-4">
              <Stat label="Просрочено" value={d.sla.breached} hint="активные тикеты" alert={d.sla.breached > 0} />
              <Stat label="Срок близко" value={d.sla.atRisk} hint="осталась четверть срока" />
              <Stat
                label="Первый ответ в срок"
                value={formatPercent(d.sla.firstResponseMetPercent)}
                hint={`за ${days} дн., среднее ${formatHours(d.sla.avgFirstResponseHours)}`}
              />
              <Stat label="Решено в срок" value={formatPercent(d.sla.resolutionMetPercent)} hint={`за ${days} дн.`} />
            </div>

            {d.overdue.length > 0 && (
              <div className="panel p-5">
                <h3 className="mb-3 text-sm font-medium">Просроченные тикеты</h3>
                <ul className="divide-y divide-line text-sm">
                  {d.overdue.map((o) => (
                    <li key={o.id}>
                      <Link to={`/tickets/${o.id}`} className="flex items-center gap-3 py-2.5 hover:text-lagoon">
                        <PriorityMark priority={o.priority} />
                        <span className="min-w-0 flex-1 truncate">{o.subject}</span>
                        <span className="hidden text-muted sm:inline">{o.assigneeName ?? 'Не назначен'}</span>
                        <span className="whitespace-nowrap text-xs text-pr-urgent">
                          {o.kind === 'FirstResponse' ? 'ответ' : 'решение'} · {formatSpan(dashboard.dataUpdatedAt - new Date(o.dueAt).getTime())}
                        </span>
                      </Link>
                    </li>
                  ))}
                </ul>
              </div>
            )}
          </section>

          <DailyChart points={d.daily} />

          <div className="grid gap-6 md:grid-cols-2">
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

          <section className="panel p-5">
            <h2 className="section-title mb-3">Нагрузка по исполнителям</h2>
            {d.workload.length === 0 ? (
              <p className="text-sm text-muted">Назначенных тикетов пока нет</p>
            ) : (
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-left text-xs text-muted">
                    <th className="pb-2 font-normal">Исполнитель</th>
                    <th className="pb-2 text-right font-normal">В работе</th>
                    <th className="pb-2 text-right font-normal">Решено за {days} дн.</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {d.workload.map((w) => (
                    <tr key={w.userId ?? 'unassigned'}>
                      <td className="py-2.5">
                        <span className="flex items-center gap-2.5">
                          <Avatar name={w.userId ? w.name : null} size="sm" title={false} />
                          <span className={w.userId ? '' : 'text-muted'}>{w.name}</span>
                        </span>
                      </td>
                      <td className={`py-2.5 text-right font-medium tabular-nums ${!w.userId && w.active > 0 ? 'text-pr-urgent' : ''}`}>
                        {w.active}
                      </td>
                      <td className="py-2.5 text-right tabular-nums">{w.resolvedInPeriod}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
    </div>
  )
}
