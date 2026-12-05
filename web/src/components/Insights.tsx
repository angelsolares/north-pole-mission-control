import { AnimatePresence, motion } from 'motion/react'
import { clock } from '../lib/format'
import type { EventKind, WorkshopEvent, WorkshopMetrics } from '../lib/types'

export interface MetricsSample {
  t: number
  throughput: number
  wip: number
  failureRate: number
}

export function Metrics({ metrics, history }: { metrics: WorkshopMetrics; history: MetricsSample[] }) {
  const tiles: { label: string; value: string; hint: string; series?: number[]; tone?: string }[] = [
    { label: 'Throughput', value: `${metrics.throughputPerMinute}/min`, hint: 'gifts loaded, last 5 min', series: history.map((h) => h.throughput), tone: 'text-pine' },
    { label: 'Work in progress', value: `${metrics.inProgress}`, hint: 'gifts on the floor', series: history.map((h) => h.wip), tone: 'text-ice' },
    { label: 'Avg cycle time', value: `${metrics.averageCycleSeconds}s`, hint: 'letter to sleigh' },
    { label: 'Failure rate', value: `${metrics.failureRatePercent}%`, hint: 'of finished tasks', series: history.map((h) => h.failureRate), tone: 'text-berry' },
    { label: 'Retries', value: `${metrics.retriesInWindow}`, hint: 'with exponential backoff' },
    { label: 'Help Desk', value: `${metrics.helpDesk}`, hint: 'dead-lettered gifts' },
    { label: 'Elf utilization', value: `${metrics.utilizationPercent}%`, hint: 'busy workers, smoothed' },
    { label: 'Gifts loaded', value: metrics.loadedTotal.toLocaleString(), hint: 'all time' },
  ]

  return (
    <section className="panel relative z-10 p-4 sm:p-6" aria-labelledby="metrics-title">
      <p className="label">Operations</p>
      <h2 id="metrics-title" className="mt-1 font-display text-xl font-bold text-white">Live metrics</h2>
      <div className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-4">
        {tiles.map((tile) => (
          <div key={tile.label} className="rounded-xl border border-white/10 bg-night/40 p-3">
            <p className="text-[11px] font-semibold text-slate-400">{tile.label}</p>
            <p className="mt-1 font-display text-2xl font-bold tabular-nums text-white">{tile.value}</p>
            {tile.series ? <Sparkline values={tile.series} className={tile.tone} /> : <div className="h-6" />}
            <p className="mt-1 text-[10px] text-slate-500">{tile.hint}</p>
          </div>
        ))}
      </div>
    </section>
  )
}

function Sparkline({ values, className }: { values: number[]; className?: string }) {
  if (values.length < 2) return <div className="h-6" />
  const max = Math.max(...values, 1)
  const points = values.map((v, i) => `${(i / (values.length - 1)) * 100},${24 - (v / max) * 22}`).join(' ')
  return (
    <svg viewBox="0 0 100 24" preserveAspectRatio="none" className={`mt-1 h-6 w-full ${className ?? ''}`} aria-hidden>
      <polyline points={points} fill="none" stroke="currentColor" strokeWidth="1.5" vectorEffect="non-scaling-stroke" />
    </svg>
  )
}

const KIND_TONE: Partial<Record<EventKind, string>> = {
  TaskFailed: 'text-berry',
  SentToHelpDesk: 'text-berry',
  CircuitOpened: 'text-berry',
  CircuitHalfOpen: 'text-gold',
  CircuitClosed: 'text-pine',
  LoadedOnSleigh: 'text-pine',
  Rescued: 'text-ice',
  StormStarted: 'text-ice',
  StormEnded: 'text-ice',
  ReworkRequested: 'text-gold',
}

export function OpsLog({ events, myOrderId }: { events: WorkshopEvent[]; myOrderId: string | null }) {
  return (
    <section className="panel relative z-10 flex flex-col p-4 sm:p-6" aria-labelledby="log-title">
      <p className="label">Audit trail</p>
      <h2 id="log-title" className="mt-1 font-display text-xl font-bold text-white">Ops log</h2>
      <ol className="mt-4 h-80 space-y-1.5 overflow-y-auto pr-1 text-xs lg:h-[22rem]" aria-live="polite">
        <AnimatePresence initial={false}>
          {events.map((e) => (
            <motion.li
              key={e.sequence}
              initial={{ opacity: 0, x: -8 }}
              animate={{ opacity: 1, x: 0 }}
              className={`rounded-md px-2 py-1 leading-snug ${e.orderId && e.orderId === myOrderId ? 'bg-gold/15' : ''} ${KIND_TONE[e.kind] ?? 'text-slate-300'}`}
            >
              <span className="mr-2 font-mono text-slate-500">{clock(e.at)}</span>
              {e.message}
            </motion.li>
          ))}
        </AnimatePresence>
        {events.length === 0 && <li className="text-slate-600">Waiting for activity…</li>}
      </ol>
    </section>
  )
}
