import {
  HttpTransportType,
  HubConnectionBuilder,
  LogLevel,
  type HubConnection,
  type IRetryPolicy,
} from '@microsoft/signalr'
import { config } from '../config'

// Переподключаемся бесконечно, с растущими паузами до 30 секунд.
// По умолчанию SignalR сдаётся меньше чем через минуту, и живые обновления пропадают до перезагрузки страницы.
const retryPolicy: IRetryPolicy = {
  nextRetryDelayInMilliseconds: ({ previousRetryCount }) => retryDelay(previousRetryCount),
}

function retryDelay(attempt: number): number {
  return Math.min(1000 * 2 ** Math.min(attempt, 5), 30_000) + Math.random() * 1000
}

export function createHub(getToken: () => string | undefined): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(`${config.apiUrl}/hubs/tickets`, {
      accessTokenFactory: () => getToken() ?? '',
      // Только WebSocket и без отдельного запроса согласования: экземпляров API несколько, и согласование
      // могло бы попасть на один из них, а соединение на другой
      skipNegotiation: true,
      transport: HttpTransportType.WebSockets,
    })
    .withAutomaticReconnect(retryPolicy)
    .configureLogging(LogLevel.Warning)
    .build()
}

// Запускает соединение и повторяет попытки, пока оно не поднимется: неудачный первый start() сам не повторяется.
// Если сервер закрыл соединение (например, истёк токен), запускает его заново.
// onReady вызывается после каждого успешного запуска. Возвращает функцию остановки.
export function startHub(conn: HubConnection, onReady: () => Promise<void>): () => void {
  let stopped = false
  let timer: number | undefined

  const attempt = async (count: number) => {
    if (stopped) return
    try {
      await conn.start()
    } catch (err) {
      if (stopped) return
      console.warn('SignalR: не удалось подключиться, повторим', err)
      timer = window.setTimeout(() => void attempt(count + 1), retryDelay(count))
      return
    }
    if (stopped) return
    try {
      await onReady()
    } catch (err) {
      if (!stopped) console.warn('SignalR:', err)
    }
  }

  conn.onclose(() => {
    if (stopped) return
    timer = window.setTimeout(() => void attempt(0), 1000)
  })

  void attempt(0)

  return () => {
    stopped = true
    window.clearTimeout(timer)
    void conn.stop()
  }
}
