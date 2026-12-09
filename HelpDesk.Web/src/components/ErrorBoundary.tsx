import { Component, type ErrorInfo, type ReactNode } from 'react'

type Props = {
  children: ReactNode
  // Когда значение меняется (например, путь страницы), показанная ошибка сбрасывается
  resetKey?: string
}
type State = { error: Error | null; resetKey?: string }

// Ловит ошибки отрисовки, чтобы вместо белого экрана показать понятное сообщение.
// Ошибки запросов к API сюда не попадают: их показывает ErrorBox на самих страницах
export class ErrorBoundary extends Component<Props, State> {
  state: State = { error: null }

  static getDerivedStateFromError(error: Error): Partial<State> {
    return { error }
  }

  // Сменился resetKey (например, пользователь перешёл на другую страницу): показанную ошибку сбрасываем
  static getDerivedStateFromProps(props: Props, state: State): Partial<State> | null {
    return props.resetKey !== state.resetKey ? { error: null, resetKey: props.resetKey } : null
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Ошибка отрисовки:', error, info.componentStack)
  }

  render() {
    if (!this.state.error) return this.props.children

    return (
      <div className="panel mx-auto mt-10 max-w-md space-y-3 p-6 text-center" role="alert">
        <h1 className="page-title">Что-то пошло не так</h1>
        <p className="text-sm text-muted">
          Страница не смогла отобразиться. Попробуйте обновить её; если ошибка повторяется, сообщите нам.
        </p>
        <p className="break-words text-xs text-muted">{this.state.error.message}</p>
        <button onClick={() => window.location.reload()} className="btn-primary">
          Обновить страницу
        </button>
      </div>
    )
  }
}
