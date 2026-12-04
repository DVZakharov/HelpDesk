// Основы слов из строки поиска. Поиск на сервере учитывает морфологию («оплата» находит «оплатить»),
// поэтому подсвечиваем по началу слова, а не по точному совпадению.
function stemsOf(query: string): string[] {
  return query
    .toLowerCase()
    .split(/\s+/)
    .map((t) => t.replace(/^["'-]+|["']+$/g, ''))
    .filter((t) => t.length >= 2)
    .map((t) => t.slice(0, Math.max(3, t.length - 2)))
}

// Короткий фрагмент вокруг первого совпадения, чтобы в списке было видно, почему найден тикет
function excerpt(text: string, stems: string[], max: number): string {
  if (text.length <= max) return text

  const lower = text.toLowerCase()
  const hits = stems.map((s) => lower.indexOf(s)).filter((i) => i >= 0)
  const first = hits.length > 0 ? Math.min(...hits) : 0
  const start = Math.max(0, first - Math.floor(max / 3))
  const end = start + max

  return (start > 0 ? '…' : '') + text.slice(start, end) + (end < text.length ? '…' : '')
}

type HighlightProps = {
  text: string
  query: string
  maxLength?: number // если задано, текст сокращается до фрагмента вокруг совпадения
}

export function Highlight({ text, query, maxLength }: HighlightProps) {
  const stems = stemsOf(query)
  if (stems.length === 0) return <>{maxLength ? excerpt(text, [], maxLength) : text}</>

  const shown = maxLength ? excerpt(text, stems, maxLength) : text
  // Нечётные элементы после split по скобочной группе это слова, чётные это разделители
  const parts = shown.split(/(\p{L}[\p{L}\p{N}]*)/u)

  return (
    <>
      {parts.map((part, i) =>
        i % 2 === 1 && stems.some((s) => part.toLowerCase().startsWith(s)) ? (
          <mark key={i} className="rounded bg-yellow-200 px-0.5 text-inherit">
            {part}
          </mark>
        ) : (
          part
        ),
      )}
    </>
  )
}