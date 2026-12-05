import { LINKS } from '../lib/links'

const PATTERNS = [
  {
    title: 'Priority work queues',
    body: 'Each station is a worker pool pulling from its own queue. Visitor letters jump ahead of background traffic, then first come, first served.',
    real: 'Order fulfillment, ticket triage, job schedulers',
  },
  {
    title: 'Retries with exponential backoff',
    body: 'A failed task is retried after 1.5s, then 3s, with jitter so retries do not stampede. Three strikes and it is dead-lettered.',
    real: 'Payment gateways, flaky third-party APIs',
  },
  {
    title: 'Circuit breakers',
    body: 'Three failures in a row trip a station open. It rests, lets one trial task through (half-open), and closes again on success.',
    real: 'Protecting downstream services during outages',
  },
  {
    title: 'Dead-letter queue',
    body: 'The Help Desk holds gifts that kept failing, so they never block the line. A person or an automatic job can replay them.',
    real: 'Azure Service Bus / SQS dead-letter queues',
  },
  {
    title: 'Write-behind persistence',
    body: 'The engine never waits on the database. Changes go into a bounded channel and a background worker saves them in batches, with Polly retries.',
    real: 'High-throughput event logging, audit trails',
  },
  {
    title: 'Crash recovery',
    body: 'On startup, unfinished orders are read back from PostgreSQL and put back in their station, so a restart loses no gifts.',
    real: 'Durable workflows, at-least-once processing',
  },
  {
    title: 'Real-time push',
    body: 'SignalR pushes a full snapshot twice a second. Clients render the latest frame, so reconnects need no state reconciliation.',
    real: 'Dashboards, trading screens, live tracking',
  },
  {
    title: 'Privacy and abuse limits',
    body: 'Only first-name initials are broadcast. Senders track their letter with a secret code. Writes are rate-limited per client, and letters are deleted after 7 days.',
    real: 'PII handling, public API hardening',
  },
  {
    title: 'Testable by design',
    body: 'Time and randomness are injected (TimeProvider, seeded Random), so every failure path is covered by fast, deterministic xUnit tests.',
    real: 'Reliable CI for time-dependent business logic',
  },
]

const STACK = [
  '.NET 10 (LTS)', 'ASP.NET Core Minimal APIs', 'SignalR', 'EF Core 10', 'PostgreSQL', 'Polly',
  'OpenAPI + Scalar', 'xUnit', 'React 19', 'TypeScript', 'Vite', 'Tailwind CSS', 'Motion', 'GitHub Actions', 'Docker',
]

function Box({ title, sub, tone }: { title: string; sub: string; tone: string }) {
  return (
    <div className={`rounded-xl border px-4 py-3 text-center ${tone}`}>
      <p className="font-display text-sm font-bold text-white">{title}</p>
      <p className="mt-0.5 text-[11px] text-slate-400">{sub}</p>
    </div>
  )
}

const Arrow = ({ label }: { label?: string }) => (
  <div className="flex flex-col items-center justify-center py-1 text-slate-500" aria-hidden>
    <span className="text-[10px]">{label}</span>
    <span className="text-lg leading-none">↓</span>
  </div>
)

export function HowItsBuilt() {
  return (
    <section id="how" className="panel relative z-10 scroll-mt-20 p-5 sm:p-8" aria-labelledby="how-title">
      <p className="label text-pine">Under the hood</p>
      <h2 id="how-title" className="mt-1 font-display text-3xl font-bold text-white">How it&apos;s built</h2>
      <p className="mt-2 max-w-3xl text-slate-300">
        The North Pole is the costume. Underneath is the kind of system I build at work: an event-driven processing
        pipeline that keeps going when parts of it fail, and shows its state to many users in real time.
      </p>

      <div className="mt-8 grid gap-8 lg:grid-cols-[minmax(0,22rem)_1fr]">
        <div aria-label="Architecture diagram">
          <Box title="React + TypeScript" sub="Vite · Tailwind · Motion" tone="border-ice/40 bg-ice/[0.06]" />
          <div className="grid grid-cols-2 gap-2">
            <Arrow label="REST · rate-limited" />
            <Arrow label="SignalR · push" />
          </div>
          <div className="grid grid-cols-2 gap-2">
            <Box title="Minimal APIs" sub="validation · ProblemDetails" tone="border-white/15 bg-white/[0.03]" />
            <Box title="Workshop hub" sub="typed SignalR hub" tone="border-white/15 bg-white/[0.03]" />
          </div>
          <Arrow />
          <Box title="Workshop engine" sub="queues · elves · breakers · storm" tone="border-gold/40 bg-gold/[0.06]" />
          <Arrow label="bounded channel" />
          <Box title="Write-behind worker" sub="batched upserts · Polly retries" tone="border-white/15 bg-white/[0.03]" />
          <Arrow label="EF Core" />
          <Box title="PostgreSQL" sub="migrations · retention jobs" tone="border-pine/40 bg-pine/[0.06]" />
        </div>

        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {PATTERNS.map((p) => (
            <article key={p.title} className="rounded-xl border border-white/10 bg-night/40 p-4">
              <h3 className="font-display font-bold text-white">{p.title}</h3>
              <p className="mt-1.5 text-sm leading-relaxed text-slate-400">{p.body}</p>
              <p className="mt-3 text-[11px] font-semibold text-ice">In the real world: {p.real}</p>
            </article>
          ))}
        </div>
      </div>

      <ul className="mt-8 flex flex-wrap gap-2">
        {STACK.map((s) => (
          <li key={s} className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold text-slate-300">{s}</li>
        ))}
      </ul>

      <div className="mt-8 flex flex-wrap gap-3">
        <a href={LINKS.github} target="_blank" rel="noreferrer" className="rounded-xl bg-white px-5 py-2.5 font-display font-bold text-night hover:bg-slate-200">
          Read the code on GitHub
        </a>
        <a href={LINKS.apiDocs} className="rounded-xl border border-white/20 px-5 py-2.5 font-display font-bold text-white hover:bg-white/10">
          Try the API
        </a>
        <a href={LINKS.linkedin} target="_blank" rel="noreferrer" className="rounded-xl border border-white/20 px-5 py-2.5 font-display font-bold text-white hover:bg-white/10">
          Connect on LinkedIn
        </a>
      </div>
    </section>
  )
}
