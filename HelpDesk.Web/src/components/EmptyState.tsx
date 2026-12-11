import type { ReactNode } from 'react'
import { Icon, type IconName } from './Icons'

type Props = {
  icon?: IconName
  title: string
  text?: string
  action?: ReactNode
  compact?: boolean
}

/** Подсказка вместо пустого места: что здесь будет и что сделать дальше. */
export function EmptyState({ icon = 'inbox', title, text, action, compact = false }: Props) {
  return (
    <div className={`flex flex-col items-center text-center ${compact ? 'px-6 py-8' : 'px-6 py-14'}`}>
      <span className="mb-3 grid h-12 w-12 place-items-center rounded-full bg-wash text-muted">
        <Icon name={icon} className="h-6 w-6" />
      </span>
      <p className="font-medium">{title}</p>
      {text && <p className="mt-1 max-w-sm text-sm text-muted">{text}</p>}
      {action && <div className="mt-5">{action}</div>}
    </div>
  )
}
