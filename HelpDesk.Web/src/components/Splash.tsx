type SplashProps = {
  title: string
  text?: string
  action?: { label: string; onClick: () => void }
}

export function Splash({ title, text, action }: SplashProps) {
  return (
    <div className="grid min-h-screen place-items-center p-6">
      <div className="max-w-md text-center">
        <h1 className="text-lg font-semibold">{title}</h1>
        {text && <p className="mt-2 text-sm text-slate-600">{text}</p>}
        {action && (
          <button
            onClick={action.onClick}
            className="mt-4 rounded-md bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-500"
          >
            {action.label}
          </button>
        )}
      </div>
    </div>
  )
}