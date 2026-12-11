import type { Ticket } from '../api/types'
import { slaFlag } from '../lib/sla'

const styles = {
  breached: 'border-pr-urgent/30 bg-pr-urgent/10 text-pr-urgent',
  atRisk: 'border-st-progress/30 bg-st-progress/10 text-st-progress',
}

export function SlaFlag({ ticket }: { ticket: Ticket }) {
  const flag = slaFlag(ticket)
  if (!flag) return null

  return (
    <span
      className={`inline-flex shrink-0 items-center whitespace-nowrap rounded-full border px-2 py-0.5 text-xs font-medium ${styles[flag.level]}`}
    >
      {flag.text}
    </span>
  )
}
