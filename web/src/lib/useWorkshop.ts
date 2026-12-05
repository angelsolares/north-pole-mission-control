import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { useEffect, useState } from 'react'
import type { WorkshopEvent, WorkshopFrame, WorkshopSnapshot } from './types'

export type ConnectionStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

const LOG_SIZE = 60
const KEEP_ALIVE_MS = 60_000

/**
 * Subscribes to the workshop hub. The server pushes a full snapshot every half second, so the
 * client never has to reconcile deltas: it just renders the latest frame.
 */
export function useWorkshop() {
  const [snapshot, setSnapshot] = useState<WorkshopSnapshot | null>(null)
  const [log, setLog] = useState<WorkshopEvent[]>([])
  const [viewers, setViewers] = useState(0)
  const [status, setStatus] = useState<ConnectionStatus>('connecting')

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/workshop')
      .withAutomaticReconnect([0, 1000, 2000, 5000, 10000, 15000])
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('Frame', (frame: WorkshopFrame) => {
      setSnapshot(frame.snapshot)
      setViewers(frame.viewers)
      if (frame.events.length > 0) {
        setLog((current) => {
          // Merge by sequence: the first frame after connecting repeats recent history.
          const known = new Set(current.map((e) => e.sequence))
          const fresh = frame.events.filter((e) => !known.has(e.sequence))
          return [...fresh.reverse(), ...current].slice(0, LOG_SIZE)
        })
      }
    })

    connection.onreconnecting(() => setStatus('reconnecting'))
    connection.onreconnected(() => setStatus('live'))
    connection.onclose(() => setStatus('offline'))

    let cancelled = false
    const start = async () => {
      try {
        await connection.start()
        if (!cancelled) setStatus('live')
      } catch {
        if (!cancelled) {
          setStatus('reconnecting')
          setTimeout(start, 3000)
        }
      }
    }
    void start()

    // The hosted container sleeps after a stretch with no HTTP requests, and a WebSocket alone
    // does not count as one. A light ping keeps it awake while someone has the page open.
    const keepAlive = setInterval(() => {
      if (document.visibilityState === 'visible') void fetch('/health', { cache: 'no-store' }).catch(() => {})
    }, KEEP_ALIVE_MS)

    return () => {
      cancelled = true
      clearInterval(keepAlive)
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
  }, [])

  return { snapshot, log, viewers, status }
}
