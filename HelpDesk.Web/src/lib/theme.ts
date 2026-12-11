import { useSyncExternalStore } from 'react'

export type ThemePreference = 'system' | 'light' | 'dark'

const KEY = 'helpdesk-theme'
const EVENT = 'helpdesk-theme-change'
const dark = () => window.matchMedia('(prefers-color-scheme: dark)')

export function readPreference(): ThemePreference {
  try {
    const v = localStorage.getItem(KEY)
    return v === 'light' || v === 'dark' ? v : 'system'
  } catch {
    return 'system'
  }
}

export function resolveTheme(pref: ThemePreference): 'light' | 'dark' {
  return pref === 'system' ? (dark().matches ? 'dark' : 'light') : pref
}

export function applyTheme(pref: ThemePreference) {
  const theme = resolveTheme(pref)
  document.documentElement.dataset.theme = theme
  document
    .querySelector('meta[name="theme-color"]')
    ?.setAttribute('content', theme === 'dark' ? '#0a1b1f' : '#0e3b43')
}

export function savePreference(pref: ThemePreference) {
  try {
    if (pref === 'system') localStorage.removeItem(KEY)
    else localStorage.setItem(KEY, pref)
  } catch {
    // хранилище недоступно: тема применится только до перезагрузки
  }
  applyTheme(pref)
  window.dispatchEvent(new Event(EVENT))
}

function subscribe(onChange: () => void) {
  const media = dark()
  const onMedia = () => {
    if (readPreference() === 'system') applyTheme('system')
    onChange()
  }
  window.addEventListener(EVENT, onChange)
  window.addEventListener('storage', onChange)
  media.addEventListener('change', onMedia)
  return () => {
    window.removeEventListener(EVENT, onChange)
    window.removeEventListener('storage', onChange)
    media.removeEventListener('change', onMedia)
  }
}

/** Выбранный пользователем вариант и тема, которая реально включена сейчас. */
export function useTheme() {
  const preference = useSyncExternalStore(subscribe, readPreference, () => 'system' as ThemePreference)
  const resolved = useSyncExternalStore(
    subscribe,
    () => resolveTheme(readPreference()),
    () => 'light' as const,
  )
  return { preference, resolved, setPreference: savePreference }
}
