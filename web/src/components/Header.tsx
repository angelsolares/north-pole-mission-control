import { useEffect, useState } from 'react'
import { nextChristmas } from '../lib/format'
import { LINKS } from '../lib/links'
import type { ConnectionStatus } from '../lib/useWorkshop'

function useCountdown() {
  const [now, setNow] = useState(() => new Date())
  useEffect(() => {
    const id = setInterval(() => setNow(new Date()), 1000)
    return () => clearInterval(id)
  }, [])

  const ms = Math.max(0, nextChristmas(now).getTime() - now.getTime())
  const s = Math.floor(ms / 1000)
  return { days: Math.floor(s / 86400), hours: Math.floor((s % 86400) / 3600), minutes: Math.floor((s % 3600) / 60), seconds: s % 60 }
}

const STATUS: Record<ConnectionStatus, { text: string; dot: string }> = {
  connecting: { text: 'Connecting', dot: 'bg-slate-400' },
  live: { text: 'Live', dot: 'bg-pine' },
  reconnecting: { text: 'Reconnecting', dot: 'bg-gold' },
  offline: { text: 'Offline', dot: 'bg-berry' },
}

export function TopBar({ status, viewers }: { status: ConnectionStatus; viewers: number }) {
  const { days, hours, minutes, seconds } = useCountdown()
  const pad = (n: number) => n.toString().padStart(2, '0')
  const state = STATUS[status]

  return (
    <header className="sticky top-0 z-30 border-b border-white/10 bg-night/80 backdrop-blur-md">
      <div className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-6 gap-y-2 px-4 py-3 sm:px-6">
        <a href="#top" className="flex items-center gap-2">
          <img src="/favicon.svg" alt="" className="h-7 w-7" />
          <span className="font-display text-base font-bold tracking-tight text-white">
            North Pole <span className="text-gold">Mission Control</span>
          </span>
        </a>

        <span className="flex items-center gap-2 rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold">
          <span className={`relative flex h-2 w-2`}>
            {status === 'live' && <span className={`absolute inline-flex h-full w-full animate-ping rounded-full ${state.dot} opacity-75`} />}
            <span className={`relative inline-flex h-2 w-2 rounded-full ${state.dot}`} />
          </span>
          {state.text}
          {status === 'live' && <span className="text-slate-400">· {viewers} watching</span>}
        </span>

        <div className="hidden items-baseline gap-1 font-display text-sm tabular-nums text-slate-300 md:flex" aria-label="Time until Christmas">
          <span className="label mr-1">Christmas in</span>
          <span className="font-bold text-white">{days}</span>d
          <span className="font-bold text-white">{pad(hours)}</span>h
          <span className="font-bold text-white">{pad(minutes)}</span>m
          <span className="font-bold text-white">{pad(seconds)}</span>s
        </div>

        <nav className="ml-auto flex items-center gap-4 text-sm font-medium text-slate-300">
          <a href="#how" className="hover:text-white">How it&apos;s built</a>
          <a href={LINKS.apiDocs} className="hover:text-white">API docs</a>
          <a href={LINKS.github} target="_blank" rel="noreferrer" className="rounded-lg bg-white px-3 py-1.5 font-semibold text-night hover:bg-slate-200">
            GitHub
          </a>
        </nav>
      </div>
    </header>
  )
}

export function Hero() {
  return (
    <div className="flex flex-col justify-center">
      <p className="label text-pine">Real-time systems demo · .NET 10 + React</p>
      <h1 className="mt-3 font-display text-4xl font-bold leading-[1.05] tracking-tight text-white sm:text-5xl">
        An order-fulfillment system <span className="text-berry">in a Santa suit.</span>
      </h1>
      <p className="mt-5 max-w-xl text-lg leading-relaxed text-slate-300">
        Every letter becomes a work order that moves through six stations, each with its own priority queue, workers
        and circuit breaker. Send one and watch your gift cross the workshop live, next to everyone else who is here
        right now.
      </p>
      <ul className="mt-5 flex flex-wrap gap-2 text-xs font-semibold text-slate-300">
        {['ASP.NET Core', 'SignalR', 'PostgreSQL', 'EF Core', 'Polly', 'React', 'TypeScript'].map((t) => (
          <li key={t} className="rounded-full border border-white/10 bg-white/5 px-3 py-1">{t}</li>
        ))}
      </ul>
      <p className="mt-6 text-sm text-slate-400">
        Designed and built by{' '}
        <a href={LINKS.linkedin} target="_blank" rel="noreferrer" className="font-semibold text-ice underline-offset-4 hover:underline">
          Angel Fabian Solares
        </a>
        , Senior Full-Stack Engineer.
      </p>
    </div>
  )
}
