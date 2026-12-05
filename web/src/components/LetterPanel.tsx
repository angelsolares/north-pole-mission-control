import { AnimatePresence, motion } from 'motion/react'
import { useEffect, useState, type FormEvent } from 'react'
import { api, ApiError } from '../lib/api'
import { clock, STAGE_ICON, STAGE_LABEL } from '../lib/format'
import { STATIONS, type City, type LetterReceipt, type LetterStatus, type OrderCard, type Stage } from '../lib/types'

const STORAGE_KEY = 'npmc:receipt'

function loadReceipt(): LetterReceipt | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    return raw ? (JSON.parse(raw) as LetterReceipt) : null
  } catch {
    return null
  }
}

export function LetterPanel({ liveCard, onReceipt }: { liveCard: OrderCard | undefined; onReceipt: (id: string | null) => void }) {
  const [receipt, setReceipt] = useState<LetterReceipt | null>(loadReceipt)

  useEffect(() => onReceipt(receipt?.orderId ?? null), [receipt, onReceipt])

  const save = (next: LetterReceipt | null) => {
    if (next) localStorage.setItem(STORAGE_KEY, JSON.stringify(next))
    else localStorage.removeItem(STORAGE_KEY)
    setReceipt(next)
  }

  return (
    <div className="panel relative z-10 p-5 sm:p-6">
      <AnimatePresence mode="wait">
        {receipt ? (
          <motion.div key="tracker" initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -8 }}>
            <GiftTracker receipt={receipt} liveCard={liveCard} onReset={() => save(null)} />
          </motion.div>
        ) : (
          <motion.div key="form" initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -8 }}>
            <LetterForm onSent={save} />
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  )
}

function LetterForm({ onSent }: { onSent: (receipt: LetterReceipt) => void }) {
  const [cities, setCities] = useState<City[]>([])
  const [firstName, setFirstName] = useState('')
  const [cityId, setCityId] = useState('')
  const [wish, setWish] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [sending, setSending] = useState(false)

  useEffect(() => {
    api.cities().then(setCities).catch(() => setErrors({ form: 'Could not load the city list. Is the API running?' }))
  }, [])

  async function submit(e: FormEvent) {
    e.preventDefault()
    setSending(true)
    setErrors({})
    try {
      onSent(await api.sendLetter({ firstName, cityId, wish }))
    } catch (err) {
      if (err instanceof ApiError && err.problem.errors) {
        setErrors(Object.fromEntries(Object.entries(err.problem.errors).map(([k, v]) => [k, v[0]])))
      } else {
        setErrors({ form: err instanceof Error ? err.message : 'Something went wrong.' })
      }
    } finally {
      setSending(false)
    }
  }

  const input =
    'mt-1.5 w-full rounded-xl border border-white/10 bg-night/60 px-3.5 py-2.5 text-white placeholder:text-slate-500 outline-none transition focus:border-gold/60 focus:ring-2 focus:ring-gold/20'

  return (
    <form onSubmit={submit} noValidate>
      <p className="label text-gold">Step 1 · Try it</p>
      <h2 className="mt-2 font-display text-2xl font-bold text-white">Write to Santa</h2>
      <p className="mt-1 text-sm text-slate-400">
        Your letter jumps the queue as a priority order. Others only ever see your initial and city.
      </p>

      <div className="mt-5 grid gap-4 sm:grid-cols-2">
        <label className="block text-sm font-medium text-slate-300">
          First name
          <input value={firstName} onChange={(e) => setFirstName(e.target.value)} maxLength={30} placeholder="Sofia" autoComplete="given-name" className={input} />
          {errors.firstName && <span className="mt-1 block text-xs text-berry">{errors.firstName}</span>}
        </label>

        <label className="block text-sm font-medium text-slate-300">
          Writing from
          <select value={cityId} onChange={(e) => setCityId(e.target.value)} className={input}>
            <option value="">Choose a city…</option>
            {cities.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} · {c.countryCode}
              </option>
            ))}
          </select>
          {errors.cityId && <span className="mt-1 block text-xs text-berry">{errors.cityId}</span>}
        </label>
      </div>

      <label className="mt-4 block text-sm font-medium text-slate-300">
        <span className="flex justify-between">
          Your wish <span className="text-xs text-slate-500">{wish.length}/140</span>
        </span>
        <textarea
          value={wish}
          onChange={(e) => setWish(e.target.value)}
          maxLength={140}
          rows={2}
          placeholder="A red bike with a bell · Una bici roja"
          className={`${input} resize-none`}
        />
        {errors.wish && <span className="mt-1 block text-xs text-berry">{errors.wish}</span>}
      </label>

      {errors.form && <p className="mt-3 rounded-lg bg-berry/10 px-3 py-2 text-sm text-berry">{errors.form}</p>}

      <button
        disabled={sending}
        className="mt-5 w-full rounded-xl bg-gradient-to-r from-berry to-rose-600 px-4 py-3 font-display font-bold text-white shadow-lg shadow-berry/20 transition hover:brightness-110 disabled:opacity-60"
      >
        {sending ? 'Sending…' : 'Send to the North Pole ✉️'}
      </button>
      <p className="mt-3 text-center text-xs text-slate-500">
        The wish text picks the toy (English or Spanish). Letters are deleted after 7 days.
      </p>
    </form>
  )
}

function GiftTracker({ receipt, liveCard, onReset }: { receipt: LetterReceipt; liveCard: OrderCard | undefined; onReset: () => void }) {
  const [status, setStatus] = useState<LetterStatus | null>(null)
  const [missing, setMissing] = useState(false)
  const [rescuing, setRescuing] = useState(false)

  const done = status?.stage === 'SleighLoaded'

  useEffect(() => {
    if (done) return
    let alive = true
    const load = () =>
      api
        .letter(receipt.trackingCode)
        .then((s) => alive && setStatus(s))
        .catch((err) => alive && err instanceof ApiError && err.problem.status === 404 && setMissing(true))
    void load()
    const id = setInterval(load, 2000)
    return () => {
      alive = false
      clearInterval(id)
    }
  }, [receipt.trackingCode, done])

  if (missing) {
    return (
      <div>
        <p className="text-slate-300">That letter is no longer in the system (letters are kept for 7 days).</p>
        <button onClick={onReset} className="mt-4 text-sm font-semibold text-gold hover:underline">Write a new letter →</button>
      </div>
    )
  }

  // The live floor is fresher than polling, so prefer it while the gift is on the floor.
  const stage: Stage = (done ? 'SleighLoaded' : liveCard?.stage) ?? status?.stage ?? 'Sorting'
  const parkedFrom = liveCard?.parkedFrom ?? status?.parkedFrom ?? null
  const elf = liveCard?.elfName ?? null
  const retryIn = liveCard?.retryInSeconds ?? null
  const position = stage === 'HelpDesk' ? STATIONS.indexOf(parkedFrom ?? 'Sorting') : stage === 'SleighLoaded' ? STATIONS.length : STATIONS.indexOf(stage)

  let headline: string
  if (stage === 'SleighLoaded') headline = 'Loaded on the sleigh! 🛷'
  else if (stage === 'HelpDesk') headline = 'Stuck at the Help Desk'
  else if (elf) headline = `${elf} is on it at the ${STAGE_LABEL[stage]}`
  else if (retryIn) headline = `Retrying at the ${STAGE_LABEL[stage]} in ${retryIn.toFixed(1)}s`
  else headline = `Waiting in line at the ${STAGE_LABEL[stage]}`

  async function rescue() {
    setRescuing(true)
    await api.rescue(receipt.orderId).catch(() => undefined)
    setRescuing(false)
  }

  return (
    <div>
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="label text-gold">Your gift</p>
          <h2 className="mt-1 font-display text-2xl font-bold text-white">
            {receipt.emoji} {receipt.category} <span className="text-slate-400">for {status?.firstName ?? receipt.publicName}</span>
          </h2>
          {status && <p className="mt-1 text-sm text-slate-400">“{status.wish}” · {status.city}, {status.countryCode}</p>}
        </div>
        <span className="mine mt-1 shrink-0 rounded-full bg-gold px-2.5 py-1 text-[11px] font-bold text-night">YOU</span>
      </div>

      <ol className="mt-5 grid grid-cols-7 gap-1.5" aria-label="Progress">
        {[...STATIONS, 'SleighLoaded' as Stage].map((s, i) => {
          const isCurrent = i === position
          const isDone = i < position
          const parked = isCurrent && stage === 'HelpDesk'
          return (
            <li key={s} className="flex flex-col items-center gap-1" title={STAGE_LABEL[s]}>
              <span
                className={`flex h-9 w-full items-center justify-center rounded-lg text-base transition ${
                  parked ? 'bg-berry/25 ring-2 ring-berry' : isCurrent ? 'bg-gold/20 ring-2 ring-gold' : isDone ? 'bg-pine/20' : 'bg-white/5 opacity-50'
                }`}
              >
                {isDone ? '✓' : STAGE_ICON[s]}
              </span>
            </li>
          )
        })}
      </ol>

      <p className={`mt-4 font-display text-lg font-semibold ${stage === 'HelpDesk' ? 'text-berry' : 'text-white'}`}>{headline}</p>

      {stage === 'HelpDesk' && (
        <button onClick={rescue} disabled={rescuing} className="mt-3 rounded-xl bg-white px-4 py-2 text-sm font-bold text-night hover:bg-slate-200 disabled:opacity-60">
          🛟 Send a rescue elf
        </button>
      )}

      {status && (
        <div className="mt-4 flex gap-4 text-xs text-slate-400">
          <span>Retries: <b className="text-slate-200">{status.totalRetries}</b></span>
          <span>Rework: <b className="text-slate-200">{status.reworkCount}</b></span>
          {status.completedAt && (
            <span>
              Total time: <b className="text-slate-200">{Math.round((Date.parse(status.completedAt) - Date.parse(status.createdAt)) / 1000)}s</b>
            </span>
          )}
        </div>
      )}

      {status && status.timeline.length > 0 && (
        <ol className="mt-4 max-h-40 space-y-1.5 overflow-y-auto border-l border-white/10 pl-3 text-xs">
          {[...status.timeline].reverse().map((t, i) => (
            <li key={`${t.at}-${i}`} className="text-slate-300">
              <span className="mr-2 font-mono text-slate-500">{clock(t.at)}</span>
              {t.message}
            </li>
          ))}
        </ol>
      )}

      <button onClick={onReset} className="mt-5 text-sm font-semibold text-gold hover:underline">
        {done ? 'Send another letter →' : 'Write another letter instead'}
      </button>
    </div>
  )
}
