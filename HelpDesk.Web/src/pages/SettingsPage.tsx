import { useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/ApiProvider'
import { useRole } from '../api/useRole'
import type { SlaPolicy, SlaRule, TenantSettings, TicketPriority } from '../api/types'
import { PriorityMark } from '../components/Badges'
import { useConfirm } from '../components/Confirm'
import { ErrorBox } from '../components/ErrorBox'
import { priorityOrder } from '../lib/labels'

const MAX_HOURS = 720

const DAYS = [
  { value: 1, label: 'Пн' },
  { value: 2, label: 'Вт' },
  { value: 3, label: 'Ср' },
  { value: 4, label: 'Чт' },
  { value: 5, label: 'Пт' },
  { value: 6, label: 'Сб' },
  { value: 7, label: 'Вс' },
]

const FALLBACK_ZONES = ['UTC', 'Europe/Kaliningrad', 'Europe/Moscow', 'Europe/Samara', 'Asia/Yekaterinburg', 'Asia/Omsk',
  'Asia/Krasnoyarsk', 'Asia/Irkutsk', 'Asia/Yakutsk', 'Asia/Vladivostok', 'Asia/Magadan', 'Asia/Kamchatka',
  'Europe/Kyiv', 'Europe/Minsk', 'Europe/London', 'Europe/Berlin', 'Asia/Almaty', 'Asia/Tbilisi', 'America/New_York']

const ruleKey: Record<TicketPriority, keyof Omit<SlaPolicy, 'hours'>> = {
  Urgent: 'urgent',
  High: 'high',
  Normal: 'normal',
  Low: 'low',
}

const toTime = (minutes: number) =>
  `${String(Math.floor(minutes / 60) % 24).padStart(2, '0')}:${String(minutes % 60).padStart(2, '0')}`

const fromTime = (value: string) => {
  const [h, m] = value.split(':').map(Number)
  return (h || 0) * 60 + (m || 0)
}

function timeZones(current: string) {
  const supported =
    typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : FALLBACK_ZONES
  const all = new Set(['UTC', ...supported, current])
  return [...all].sort((a, b) => a.localeCompare(b))
}

function validate(name: string, sla: SlaPolicy): string[] {
  const problems: string[] = []
  if (!name.trim()) problems.push('Укажите название организации')

  for (const p of priorityOrder) {
    const r = sla[ruleKey[p]]
    const inRange = (n: number) => Number.isInteger(n) && n >= 1 && n <= MAX_HOURS
    if (!inRange(r.firstResponseHours) || !inRange(r.resolutionHours)) {
      problems.push(`Сроки должны быть целыми числами от 1 до ${MAX_HOURS} часов`)
      break
    }
    if (r.resolutionHours < r.firstResponseHours) {
      problems.push('Срок решения не может быть меньше срока первого ответа')
      break
    }
  }

  const h = sla.hours
  if (h.enabled) {
    if (h.days.length === 0) problems.push('Выберите хотя бы один рабочий день')
    if (h.endMinute - h.startMinute < 60) problems.push('Рабочий день должен длиться не меньше часа')
  }
  return problems
}

function SettingsForm({ data }: { data: TenantSettings }) {
  const { api, tenantId } = useApi()
  const queryClient = useQueryClient()
  const confirm = useConfirm()

  const [name, setName] = useState(data.name)
  const [sla, setSla] = useState<SlaPolicy>(data.sla)
  const [problems, setProblems] = useState<string[]>([])
  const [saved, setSaved] = useState(false)

  const zones = useMemo(() => timeZones(sla.hours.timeZone), [sla.hours.timeZone])

  const save = useMutation({
    mutationFn: () => api.put<TenantSettings>('/api/tenant/settings', { name: name.trim(), sla }),
    onSuccess: async (result) => {
      queryClient.setQueryData(['settings', tenantId], result)
      // сроки и название видны в списках, на карточках и в дашборде
      await queryClient.invalidateQueries({ predicate: (q) => q.queryKey[0] !== 'settings' })
      setSaved(true)
    },
  })

  const changed = name.trim() !== data.name || JSON.stringify(sla) !== JSON.stringify(data.sla)

  const touch = () => setSaved(false)
  const setRule = (p: TicketPriority, patch: Partial<SlaRule>) => {
    touch()
    setSla((s) => ({ ...s, [ruleKey[p]]: { ...s[ruleKey[p]], ...patch } }))
  }
  const setHours = (patch: Partial<SlaPolicy['hours']>) => {
    touch()
    setSla((s) => ({ ...s, hours: { ...s.hours, ...patch } }))
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const found = validate(name, sla)
    setProblems(found)
    if (found.length === 0) save.mutate()
  }

  const reset = async () => {
    const ok = await confirm({
      title: 'Вернуть сроки по умолчанию?',
      text: 'Сроки по приоритетам и рабочее время будут заменены стандартными значениями. Изменения вступят в силу после сохранения.',
      confirmLabel: 'Вернуть',
    })
    if (!ok) return
    touch()
    setSla(data.defaults)
  }

  const toggleWorking = (enabled: boolean) => {
    const zone = Intl.DateTimeFormat().resolvedOptions().timeZone
    setHours({
      enabled,
      timeZone: enabled && sla.hours.timeZone === 'UTC' && zone ? zone : sla.hours.timeZone,
    })
  }

  const toggleDay = (day: number) =>
    setHours({
      days: sla.hours.days.includes(day) ? sla.hours.days.filter((d) => d !== day) : [...sla.hours.days, day].sort(),
    })

  return (
    <form onSubmit={submit} className="space-y-6" noValidate>
      <section className="panel space-y-4 p-5">
        <h2 className="section-title">Организация</h2>
        <div>
          <label htmlFor="org-name" className="text-sm font-medium">
            Название
          </label>
          <input
            id="org-name"
            className="field mt-1.5"
            value={name}
            maxLength={100}
            onChange={(e) => {
              touch()
              setName(e.target.value)
            }}
          />
          <p className="mt-1.5 text-xs text-muted">
            Адрес организации <span className="font-mono">{data.slug}</span> изменить нельзя.
          </p>
        </div>
      </section>

      <section className="panel space-y-4 p-5">
        <div>
          <h2 className="section-title">Сроки SLA</h2>
          <p className="mt-1 text-sm text-muted">
            Сроки считаются от создания тикета. После сохранения они пересчитываются у всех тикетов, в том числе
            уже созданных.
          </p>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full min-w-[22rem] text-sm">
            <thead>
              <tr className="text-left text-xs text-muted">
                <th className="pb-2 pr-3 font-medium">Приоритет</th>
                <th className="pb-2 pr-3 font-medium">Первый ответ, ч</th>
                <th className="pb-2 font-medium">Решение, ч</th>
              </tr>
            </thead>
            <tbody>
              {priorityOrder
                .slice()
                .reverse()
                .map((p) => {
                  const rule = sla[ruleKey[p]]
                  return (
                    <tr key={p} className="border-t border-line">
                      <td className="py-2 pr-3">
                        <PriorityMark priority={p} label />
                      </td>
                      <td className="py-2 pr-3">
                        <input
                          type="number"
                          min={1}
                          max={MAX_HOURS}
                          aria-label={`Первый ответ, часов: ${p}`}
                          className="field w-24"
                          value={Number.isNaN(rule.firstResponseHours) ? '' : rule.firstResponseHours}
                          onChange={(e) => setRule(p, { firstResponseHours: e.target.valueAsNumber })}
                        />
                      </td>
                      <td className="py-2">
                        <input
                          type="number"
                          min={1}
                          max={MAX_HOURS}
                          aria-label={`Решение, часов: ${p}`}
                          className="field w-24"
                          value={Number.isNaN(rule.resolutionHours) ? '' : rule.resolutionHours}
                          onChange={(e) => setRule(p, { resolutionHours: e.target.valueAsNumber })}
                        />
                      </td>
                    </tr>
                  )
                })}
            </tbody>
          </table>
        </div>
      </section>

      <section className="panel space-y-4 p-5">
        <div>
          <h2 className="section-title">Рабочее время</h2>
          <p className="mt-1 text-sm text-muted">
            Если включить, часы SLA идут только в рабочие часы: тикет, созданный вечером в пятницу, будет ждать
            до утра понедельника.
          </p>
        </div>

        <label className="flex cursor-pointer items-center gap-3 text-sm font-medium">
          <input
            type="checkbox"
            className="h-4 w-4 accent-[var(--color-harbor)]"
            checked={sla.hours.enabled}
            onChange={(e) => toggleWorking(e.target.checked)}
          />
          Считать сроки только в рабочее время
        </label>

        {sla.hours.enabled && (
          <div className="space-y-4 border-t border-line pt-4">
            <div>
              <label htmlFor="tz" className="text-sm font-medium">
                Часовой пояс
              </label>
              <select
                id="tz"
                className="field mt-1.5 max-w-xs"
                value={sla.hours.timeZone}
                onChange={(e) => setHours({ timeZone: e.target.value })}
              >
                {zones.map((z) => (
                  <option key={z} value={z}>
                    {z}
                  </option>
                ))}
              </select>
            </div>

            <fieldset>
              <legend className="text-sm font-medium">Рабочие дни</legend>
              <div className="mt-1.5 flex flex-wrap gap-2">
                {DAYS.map((d) => {
                  const on = sla.hours.days.includes(d.value)
                  return (
                    <button
                      key={d.value}
                      type="button"
                      aria-pressed={on}
                      onClick={() => toggleDay(d.value)}
                      className={`h-9 w-11 rounded-lg border text-sm font-medium transition-colors ${
                        on ? 'border-harbor bg-harbor text-white' : 'border-line bg-surface text-muted hover:bg-wash'
                      }`}
                    >
                      {d.label}
                    </button>
                  )
                })}
              </div>
            </fieldset>

            <div className="flex flex-wrap items-end gap-4">
              <div>
                <label htmlFor="from" className="text-sm font-medium">
                  С
                </label>
                <input
                  id="from"
                  type="time"
                  className="field mt-1.5 w-32"
                  value={toTime(sla.hours.startMinute)}
                  onChange={(e) => setHours({ startMinute: fromTime(e.target.value) })}
                />
              </div>
              <div>
                <label htmlFor="to" className="text-sm font-medium">
                  До
                </label>
                <input
                  id="to"
                  type="time"
                  className="field mt-1.5 w-32"
                  value={toTime(sla.hours.endMinute === 1440 ? 1439 : sla.hours.endMinute)}
                  onChange={(e) => setHours({ endMinute: fromTime(e.target.value) })}
                />
              </div>
            </div>
          </div>
        )}
      </section>

      {problems.length > 0 && (
        <div role="alert" className="rounded-lg border border-pr-urgent/25 bg-pr-urgent/10 px-3 py-2 text-sm text-pr-urgent">
          <ul className="list-disc pl-5">
            {problems.map((p) => (
              <li key={p}>{p}</li>
            ))}
          </ul>
        </div>
      )}
      <ErrorBox error={save.error} />

      <div className="flex flex-wrap items-center gap-3">
        <button disabled={save.isPending || !changed} className="btn-primary">
          {save.isPending ? 'Сохранение…' : 'Сохранить'}
        </button>
        <button type="button" onClick={() => void reset()} className="btn-secondary">
          Сбросить сроки по умолчанию
        </button>
        <span role="status" className="text-sm text-st-resolved">
          {saved && !changed ? 'Сохранено' : ''}
        </span>
      </div>
    </form>
  )
}

export function SettingsPage() {
  const { api, tenantId } = useApi()
  const { role, isLoading } = useRole()
  const isAdmin = role === 'admin'

  const settings = useQuery({
    queryKey: ['settings', tenantId],
    queryFn: () => api.get<TenantSettings>('/api/tenant/settings'),
    enabled: isAdmin,
  })

  if (isLoading) return null

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <h1 className="page-title">Настройки организации</h1>

      {!isAdmin && <p className="text-sm text-muted">Настройки доступны администратору организации.</p>}
      {isAdmin && settings.isPending && <p className="text-sm text-muted">Загрузка…</p>}
      {isAdmin && <ErrorBox error={settings.error} />}
      {settings.data && <SettingsForm key={tenantId} data={settings.data} />}
    </div>
  )
}
