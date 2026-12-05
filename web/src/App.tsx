import { useCallback, useEffect, useRef, useState, type CSSProperties } from 'react'
import { Floor } from './components/Floor'
import { Hero, TopBar } from './components/Header'
import { HowItsBuilt } from './components/HowItsBuilt'
import { Metrics, OpsLog, type MetricsSample } from './components/Insights'
import { LetterPanel } from './components/LetterPanel'
import { LINKS } from './lib/links'
import type { WorkshopMetrics } from './lib/types'
import { useWorkshop } from './lib/useWorkshop'

const HISTORY_SIZE = 60
const SAMPLE_EVERY_MS = 2000

export function App() {
  const { snapshot, log, viewers, status } = useWorkshop()
  const [myOrderId, setMyOrderId] = useState<string | null>(null)
  const history = useMetricsHistory(snapshot?.metrics)
  const onReceipt = useCallback((id: string | null) => setMyOrderId(id), [])

  const liveCard = snapshot?.orders.find((o) => o.id === myOrderId)

  return (
    <div id="top">
      <Snow storm={snapshot?.storm.active ?? false} />
      <TopBar status={status} viewers={viewers} />

      <main className="relative mx-auto max-w-7xl space-y-6 px-4 py-8 sm:px-6 sm:py-12">
        <div className="grid gap-8 lg:grid-cols-[1.1fr_1fr] lg:gap-12">
          <Hero />
          <LetterPanel liveCard={liveCard} onReceipt={onReceipt} />
        </div>

        {snapshot ? (
          <>
            <Floor snapshot={snapshot} myOrderId={myOrderId} />
            <div className="grid gap-6 lg:grid-cols-[1.4fr_1fr]">
              <Metrics metrics={snapshot.metrics} history={history} />
              <OpsLog events={log} myOrderId={myOrderId} />
            </div>
          </>
        ) : (
          <div className="panel relative z-10 p-10 text-center text-slate-400">
            {status === 'offline' ? 'The workshop is offline. Refresh to try again.' : 'Opening the workshop doors…'}
          </div>
        )}

        <HowItsBuilt />

        <footer className="relative z-10 pt-4 pb-8 text-center text-xs leading-relaxed text-slate-500">
          An original portfolio project by{' '}
          <a href={LINKS.linkedin} target="_blank" rel="noreferrer" className="text-slate-300 hover:underline">
            Angel Fabian Solares
          </a>
          . Background letters are simulated; only first-name initials are ever shown publicly.
        </footer>
      </main>
    </div>
  )
}

/** Samples the metrics every couple of seconds for the sparklines. */
function useMetricsHistory(metrics: WorkshopMetrics | undefined) {
  const [history, setHistory] = useState<MetricsSample[]>([])
  const lastSample = useRef(0)

  useEffect(() => {
    if (!metrics) return
    const now = Date.now()
    if (now - lastSample.current < SAMPLE_EVERY_MS) return
    lastSample.current = now
    setHistory((h) =>
      [...h, { t: now, throughput: metrics.throughputPerMinute, wip: metrics.inProgress, failureRate: metrics.failureRatePercent }].slice(
        -HISTORY_SIZE,
      ),
    )
  }, [metrics])

  return history
}

// Generated once at load, so renders stay pure.
const FLAKES = Array.from({ length: 60 }, (_, i) => ({
  id: i,
  left: Math.random() * 100,
  size: 6 + Math.random() * 10,
  duration: 9 + Math.random() * 12,
  delay: -Math.random() * 20,
  drift: (Math.random() - 0.5) * 120,
}))

function Snow({ storm }: { storm: boolean }) {
  const visible = storm ? FLAKES : FLAKES.slice(0, 22)

  return (
    <div aria-hidden>
      {visible.map((f) => (
        <span
          key={f.id}
          className="snowflake"
          style={
            {
              left: `${f.left}vw`,
              fontSize: f.size,
              animationDuration: `${storm ? f.duration / 3 : f.duration}s`,
              animationDelay: `${f.delay}s`,
              '--drift': `${storm ? f.drift * 3 : f.drift}px`,
            } as CSSProperties
          }
        >
          ❄
        </span>
      ))}
    </div>
  )
}
