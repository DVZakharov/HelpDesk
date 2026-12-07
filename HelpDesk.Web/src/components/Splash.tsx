import { LogoMark } from './Icons'

type SplashProps = {
  title: string
  text?: string
  action?: { label: string; onClick: () => void }
}

export function Splash({ title, text, action }: SplashProps) {
  return (
    <div className="grid min-h-screen place-items-center p-6">
      <div className="flex max-w-md flex-col items-center text-center">
        <LogoMark className="mb-5 h-10 w-10" />
        <h1 className="text-lg font-semibold">{title}</h1>
        {text && <p className="mt-2 text-sm text-muted">{text}</p>}
        {action && (
          <button onClick={action.onClick} className="btn-primary mt-5">
            {action.label}
          </button>
        )}
      </div>
    </div>
  )
}
