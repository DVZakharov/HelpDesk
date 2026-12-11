const tints = [
  'bg-[#dbe9e6] text-[#1d4d52] dark:bg-[#1f3b3d] dark:text-[#a9d8d3]',
  'bg-[#e3e6f3] text-[#33406e] dark:bg-[#262c47] dark:text-[#b4bff0]',
  'bg-[#f1e4dc] text-[#704024] dark:bg-[#43302a] dark:text-[#f0c3a6]',
  'bg-[#e9e2f0] text-[#503a6b] dark:bg-[#38294a] dark:text-[#d2bdf0]',
  'bg-[#e5ecd6] text-[#42551f] dark:bg-[#2f3a1f] dark:text-[#cde39d]',
  'bg-[#f0e1e6] text-[#6e2b3d] dark:bg-[#43252f] dark:text-[#f0b4c4]',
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
