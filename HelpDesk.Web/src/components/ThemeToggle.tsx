import { useTheme } from '../lib/theme'
import { Icon } from './Icons'

export function ThemeToggle() {
  const { resolved, setPreference } = useTheme()
  const toDark = resolved === 'light'
  const label = toDark ? 'Включить тёмную тему' : 'Включить светлую тему'

  return (
    <button
      onClick={() => setPreference(toDark ? 'dark' : 'light')}
      aria-label={label}
      title={label}
      className="grid h-9 w-9 place-items-center rounded-lg text-white/80 transition-colors hover:bg-white/10 hover:text-white"
    >
      <Icon name={toDark ? 'moon' : 'sun'} />
    </button>
  )
}
