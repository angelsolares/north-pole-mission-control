import { AnimatePresence, LayoutGroup, motion } from 'motion/react'
import { useState } from 'react'
import { api, ApiError } from '../lib/api'
import { STAGE_ICON } from '../lib/format'
import type { CircuitState, OrderCard, StationView, WorkshopSnapshot } from '../lib/types'

const QUEUE_VISIBLE = 10

export function Floor({ snapshot, myOrderId }: { snapshot: WorkshopSnapshot; myOrderId: string | null }) {
  const byId = new Map(snapshot.orders.map((o) => [o.id, o]))
  const parked = snapshot.orders.filter((o) => o.stage === 'HelpDesk')

  return (
    <section className="panel relative z-10 p-4 sm:p-6" aria-labelledby="floor-title">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="label">Step 2 · Watch it live</p>
          <h2 id="floor-title" className="mt-1 font-display text-2xl font-bold text-white">The workshop floor</h2>
          <p className="mt-1 max-w-2xl text-sm text-slate-400">
            Each station is a worker pool pulling from its own priority queue. Gifts glide to the next station as elves
            finish. <span className="text-gold">Gold</span> is your gift, <span className="text-ice">blue</span> are other
            visitors, and ⏳ marks a gift waiting out its retry backoff.
          </p>
        </div>
        <StormButton snapshot={snapshot} />
      </div>

      <AnimatePresence>
        {snapshot.storm.active && (
          <motion.div
            initial={{ opacity: 0, height: 0 }}
            animate={{ opacity: 1, height: 'auto' }}
            exit={{ opacity: 0, height: 0 }}
            className="mt-4 overflow-hidden rounded-xl border border-ice/30 bg-ice/10 px-4 py-2.5 text-sm text-ice"
          >
            🌨️ <b>Blizzard in progress.</b>{' '}
            {snapshot.storm.outage && (
              <>
                The <b>{snapshot.stations.find((s) => s.stage === snapshot.storm.outage)?.name}</b> lost power.{' '}
              </>
            )}
            Everything fails more and runs slower. Watch retries back off, the breaker trip ⚡ and test its way back, and
            gifts land at the Help Desk.
          </motion.div>
        )}
      </AnimatePresence>

      <LayoutGroup>
        <div className="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-6">
          {snapshot.stations.map((station) => (
            <Station
              key={station.stage}
              station={station}
              byId={byId}
              orders={snapshot.orders}
              myOrderId={myOrderId}
              outage={snapshot.storm.outage === station.stage}
            />
          ))}
        </div>

        <div className="mt-3 grid gap-3 lg:grid-cols-[1fr_2fr]">
          <HelpDesk parked={parked} myOrderId={myOrderId} />
          <Sleigh loaded={snapshot.recentlyLoaded} myOrderId={myOrderId} />
        </div>
      </LayoutGroup>
    </section>
  )
}

function Station({
  station,
  byId,
  orders,
  myOrderId,
  outage,
}: {
  station: StationView
  byId: Map<string, OrderCard>
  orders: OrderCard[]
  myOrderId: string | null
  outage: boolean
}) {
  const waiting = orders.filter((o) => o.stage === station.stage && !o.elfName)
  // Show the user's own gift even when the queue is long.
  const mineIndex = waiting.findIndex((o) => o.id === myOrderId)
  const visible = waiting.slice(0, QUEUE_VISIBLE)
  if (mineIndex >= QUEUE_VISIBLE) visible[QUEUE_VISIBLE - 1] = waiting[mineIndex]

  const open = station.circuit === 'Open'

  return (
    <div
      className={`relative flex min-h-64 flex-col rounded-xl border p-3 transition-colors ${
        open ? 'border-berry/60 bg-berry/[0.07]' : station.isBottleneck ? 'border-gold/40 bg-gold/[0.04]' : 'border-white/10 bg-night/40'
      }`}
    >
      <div className="flex items-start justify-between gap-2">
        <h3 className="font-display text-sm font-bold leading-tight text-white">
          <span className="mr-1">{STAGE_ICON[station.stage]}</span>
          {station.name}
        </h3>
        <CircuitBadge state={station.circuit} />
      </div>
      {outage && <p className="mt-1 text-[11px] font-semibold text-ice">🌨️ Power outage</p>}
      {station.isBottleneck && !open && !outage && <p className="mt-1 text-[11px] font-semibold text-gold">🐢 Bottleneck</p>}

      <ul className="mt-3 space-y-2">
        {station.elves.map((elf) => {
          const order = elf.orderId ? byId.get(elf.orderId) : undefined
          return (
            <li key={elf.name} className="flex items-center gap-2 rounded-lg bg-white/[0.04] p-1.5">
              <span className="text-lg" aria-hidden>🧝</span>
              <div className="min-w-0 flex-1">
                <p className="truncate text-[11px] font-semibold text-slate-300">{elf.name}</p>
                <div className="mt-1 h-1.5 overflow-hidden rounded-full bg-white/10">
                  <div
                    className={`h-full rounded-full transition-[width] duration-500 ease-linear ${order ? 'bg-pine' : 'bg-transparent'}`}
                    style={{ width: `${Math.round(elf.progress * 100)}%` }}
                  />
                </div>
              </div>
              <div className="flex h-8 w-8 items-center justify-center">
                {order ? <Token order={order} mine={order.id === myOrderId} /> : <span className="text-[10px] text-slate-600">idle</span>}
              </div>
            </li>
          )
        })}
      </ul>

      <div className="mt-3 flex flex-1 flex-wrap content-start gap-1.5">
        {visible.map((o) => (
          <Token key={o.id} order={o} mine={o.id === myOrderId} />
        ))}
        {waiting.length > QUEUE_VISIBLE && (
          <span className="flex h-8 items-center px-1 text-xs font-semibold text-slate-400">+{waiting.length - QUEUE_VISIBLE}</span>
        )}
      </div>

      <div className="mt-3 flex justify-between border-t border-white/10 pt-2 text-[11px] text-slate-400">
        <span>
          Queue <b className="text-slate-200">{station.queued}</b>
        </span>
        <span>
          Done <b className="text-slate-200">{station.processed}</b>
        </span>
      </div>

      {open && (
        <div className="pointer-events-none absolute inset-x-3 bottom-12 rounded-lg bg-berry/90 px-2 py-1.5 text-center text-[11px] font-bold text-white">
          ⚡ Breaker open · no new work
        </div>
      )}
    </div>
  )
}

const CIRCUIT: Record<CircuitState, { label: string; className: string }> = {
  Closed: { label: 'Healthy', className: 'bg-pine/15 text-pine' },
  Open: { label: 'Open', className: 'bg-berry/20 text-berry' },
  HalfOpen: { label: 'Testing', className: 'bg-gold/20 text-gold' },
}

function CircuitBadge({ state }: { state: CircuitState }) {
  const c = CIRCUIT[state]
  return (
    <span className={`shrink-0 rounded-full px-2 py-0.5 text-[10px] font-bold ${c.className}`} title={`Circuit breaker: ${state}`}>
      {c.label}
    </span>
  )
}

function Token({ order, mine }: { order: OrderCard; mine: boolean }) {
  const backingOff = order.retryInSeconds !== null
  const tone = mine
    ? 'mine bg-gold/25 ring-2 ring-gold'
    : order.isVisitor
      ? 'bg-ice/15 ring-1 ring-ice/60'
      : 'bg-white/[0.07] ring-1 ring-white/10'

  return (
    <motion.div
      layoutId={order.id}
      initial={{ opacity: 0, scale: 0.6 }}
      animate={{ opacity: backingOff ? 0.55 : 1, scale: 1 }}
      transition={{ duration: 0.3, layout: { duration: 0.45, ease: 'easeInOut' } }}
      title={`${order.publicName} · ${order.city}${backingOff ? ` · retry in ${order.retryInSeconds}s` : ''}`}
      className={`relative flex h-8 w-8 shrink-0 items-center justify-center rounded-lg text-base ${tone}`}
    >
      {order.emoji}
      {backingOff && <span className="absolute -top-1.5 -right-1.5 text-[10px]">⏳</span>}
      {mine && <span className="absolute -bottom-2 rounded bg-gold px-1 text-[8px] font-black text-night">YOU</span>}
    </motion.div>
  )
}

function HelpDesk({ parked, myOrderId }: { parked: OrderCard[]; myOrderId: string | null }) {
  const [busy, setBusy] = useState<string | null>(null)

  async function rescue(id: string) {
    setBusy(id)
    await api.rescue(id).catch(() => undefined)
    setBusy(null)
  }

  return (
    <div className={`rounded-xl border p-3 ${parked.length > 0 ? 'border-berry/40 bg-berry/[0.05]' : 'border-white/10 bg-night/40'}`}>
      <div className="flex items-center justify-between">
        <h3 className="font-display text-sm font-bold text-white">🧯 Help Desk</h3>
        <span className="text-[11px] text-slate-400">dead-letter queue</span>
      </div>
      <p className="mt-1 text-xs text-slate-400">Gifts that failed 3 times wait here. Rescue one, or the Head Elf will in 40s.</p>
      <div className="mt-3 flex min-h-10 flex-wrap gap-2">
        {parked.length === 0 && <span className="text-xs text-slate-600">All clear.</span>}
        {parked.map((o) => (
          <div key={o.id} className="flex items-center gap-1.5 rounded-lg bg-white/[0.04] py-1 pr-1.5 pl-1">
            <Token order={o} mine={o.id === myOrderId} />
            <button
              onClick={() => rescue(o.id)}
              disabled={busy === o.id}
              className="rounded-md bg-white px-2 py-1 text-[11px] font-bold text-night hover:bg-slate-200 disabled:opacity-50"
            >
              Rescue
            </button>
          </div>
        ))}
      </div>
    </div>
  )
}

function Sleigh({ loaded, myOrderId }: { loaded: OrderCard[]; myOrderId: string | null }) {
  return (
    <div className="rounded-xl border border-pine/30 bg-pine/[0.05] p-3">
      <div className="flex items-center justify-between">
        <h3 className="font-display text-sm font-bold text-white">🛷 On the sleigh</h3>
        <span className="text-[11px] text-slate-400">latest {loaded.length}</span>
      </div>
      <div className="mt-3 flex min-h-10 flex-wrap gap-2">
        {loaded.length === 0 && <span className="text-xs text-slate-600">Waiting for the first gift…</span>}
        {loaded.map((o) => (
          <div key={o.id} className="flex items-center gap-1.5 rounded-lg bg-white/[0.04] py-1 pr-2 pl-1" title={`${o.publicName} · ${o.city}`}>
            <Token order={o} mine={o.id === myOrderId} />
            <span className="text-[11px] text-slate-300">
              {o.city} <span className="text-[9px] font-bold text-slate-500">{o.countryCode}</span>
            </span>
          </div>
        ))}
      </div>
    </div>
  )
}

function StormButton({ snapshot }: { snapshot: WorkshopSnapshot }) {
  const [error, setError] = useState<string | null>(null)
  const serverNow = Date.parse(snapshot.at)
  const { active, endsAt, availableAt } = snapshot.storm
  const secondsLeft = (iso: string | null) => (iso ? Math.max(0, Math.ceil((Date.parse(iso) - serverNow) / 1000)) : 0)

  let label = 'Unleash a blizzard 🌨️'
  if (active) label = `Blizzard raging · ${secondsLeft(endsAt)}s`
  else if (availableAt) label = `Skies clearing · ${secondsLeft(availableAt)}s`

  async function start() {
    setError(null)
    try {
      await api.startStorm()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not start the storm.')
    }
  }

  return (
    <div className="flex flex-col items-end gap-1">
      <button
        onClick={start}
        disabled={active || availableAt !== null}
        className="rounded-xl border border-ice/40 bg-ice/10 px-4 py-2.5 font-display text-sm font-bold text-ice transition hover:bg-ice/20 disabled:cursor-not-allowed disabled:opacity-60"
      >
        {label}
      </button>
      <span className="text-[11px] text-slate-500">{error ?? 'Chaos engineering: inject failures on purpose'}</span>
    </div>
  )
}
