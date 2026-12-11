import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react'

export type ConfirmOptions = {
  title: string
  text?: string
  confirmLabel?: string
  cancelLabel?: string
  /** Опасное действие: кнопка подтверждения красная. */
  danger?: boolean
}

type Pending = { options: ConfirmOptions; resolve: (ok: boolean) => void }

const ConfirmContext = createContext<(options: ConfirmOptions) => Promise<boolean>>(() => Promise.resolve(false))

/** Возвращает функцию, которая показывает окно подтверждения и отвечает true, если пользователь согласился. */
export function useConfirm() {
  return useContext(ConfirmContext)
}

export function ConfirmProvider({ children }: { children: ReactNode }) {
  const [pending, setPending] = useState<Pending | null>(null)
  const dialog = useRef<HTMLDialogElement>(null)

  const confirm = useCallback(
    (options: ConfirmOptions) => new Promise<boolean>((resolve) => setPending({ options, resolve })),
    [],
  )

  useEffect(() => {
    if (pending && dialog.current && !dialog.current.open) dialog.current.showModal()
  }, [pending])

  const answer = (ok: boolean) => {
    pending?.resolve(ok)
    dialog.current?.close()
    setPending(null)
  }

  const o = pending?.options

  return (
    <ConfirmContext.Provider value={confirm}>
      {children}
      {pending && o && (
        <dialog
          ref={dialog}
          aria-labelledby="confirm-title"
          onCancel={(e) => {
            e.preventDefault()
            answer(false)
          }}
          onClick={(e) => {
            if (e.target === dialog.current) answer(false)
          }}
          className="m-auto w-[calc(100%-2rem)] max-w-sm rounded-xl border border-line bg-surface p-0 text-ink shadow-2xl backdrop:bg-black/50"
        >
          <div className="p-5">
            <h2 id="confirm-title" className="text-base font-semibold">
              {o.title}
            </h2>
            {o.text && <p className="mt-2 text-sm leading-relaxed text-muted">{o.text}</p>}
          </div>
          <div className="flex justify-end gap-2 border-t border-line px-5 py-3">
            <button autoFocus onClick={() => answer(false)} className="btn-secondary">
              {o.cancelLabel ?? 'Отмена'}
            </button>
            <button onClick={() => answer(true)} className={o.danger ? 'btn-danger-solid' : 'btn-primary'}>
              {o.confirmLabel ?? 'Подтвердить'}
            </button>
          </div>
        </dialog>
      )}
    </ConfirmContext.Provider>
  )
}
