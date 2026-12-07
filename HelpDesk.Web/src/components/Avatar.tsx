// Мягкие тона для аватаров: различимы между собой, но не спорят с цветами статусов
const tints = [
  'bg-[#dbe9e6] text-[#1d4d52]',
  'bg-[#e3e6f3] text-[#33406e]',
  'bg-[#f1e4dc] text-[#704024]',
  'bg-[#e9e2f0] text-[#503a6b]',
  'bg-[#e5ecd6] text-[#42551f]',
  'bg-[#f0e1e6] text-[#6e2b3d]',
]

function hash(s: string) {
  let h = 0
  for (const ch of s) h = (h * 31 + ch.charCodeAt(0)) >>> 0
  return h
}

function initials(name: string) {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  return (parts[0][0] + (parts.length > 1 ? parts[1][0] : '')).toUpperCase()
}

type AvatarProps = { name: string | null | undefined; size?: 'sm' | 'md' | 'lg'; title?: boolean }

const sizes = { sm: 'h-6 w-6 text-[0.65rem]', md: 'h-8 w-8 text-xs', lg: 'h-10 w-10 text-sm' }

// Пустой пунктирный кружок означает «не назначен»
export function Avatar({ name, size = 'md', title = true }: AvatarProps) {
  if (!name) {
    return (
      <span
        title={title ? 'Не назначен' : undefined}
        className={`inline-block shrink-0 rounded-full border border-dashed border-muted/50 ${sizes[size].split(' ').slice(0, 2).join(' ')}`}
      />
    )
  }
  return (
    <span
      title={title ? name : undefined}
      aria-hidden="true"
      className={`inline-grid shrink-0 place-items-center rounded-full font-semibold ${sizes[size]} ${tints[hash(name) % tints.length]}`}
    >
      {initials(name)}
    </span>
  )
}
