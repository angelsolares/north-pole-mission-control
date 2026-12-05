# 🎄 North Pole Mission Control

**A real-time order-fulfillment system in a Santa suit.**

**Live demo: [northpole-hq.pages.dev](https://northpole-hq.pages.dev)** · API docs at [/docs](https://northpole-hq.pages.dev/docs)

Send a letter to Santa and watch it become a work order that moves through a live workshop: six stations,
each with its own priority queue, workers and circuit breaker. Everyone on the page sees the same floor at
the same time. Press **Unleash a blizzard** to inject failures and watch the system retry, trip breakers,
dead-letter what it cannot handle, and recover on its own.

The North Pole is the costume. Underneath is the kind of system I build at work: an event-driven
processing pipeline that keeps going when parts of it fail, persists everything, and streams its state to
many users in real time.

**Stack:** .NET 10 (LTS) · ASP.NET Core Minimal APIs · SignalR · EF Core 10 · PostgreSQL · Polly ·
React 19 · TypeScript · Vite · Tailwind CSS · Motion · xUnit · GitHub Actions · Docker

---

## What to look at

| On screen | What it really is |
| --- | --- |
| Letters jumping the line | **Priority work queues.** Visitor letters go ahead of background traffic, then first come, first served. |
| 🧝 Elves at each station | **Worker pools** pulling from a queue, with per-task progress. |
| ⏳ on a gift | **Retry with exponential backoff and jitter** (1.5s, then 3s, ±20%). |
| ⚡ *Breaker open* | **Circuit breaker** per station: opens after 3 consecutive failures, half-opens to test one task, closes on success. |
| 🧯 Help Desk | **Dead-letter queue.** Gifts that failed 3 times are parked; anyone can replay them, or the Head Elf does after 40s. |
| 🌨️ Blizzard | **Chaos engineering.** One random station loses power (partial outage) while everything else gets slower and flakier. |
| Live metrics | Throughput, cycle time, failure rate, retries, utilization and bottleneck detection over a sliding 5-minute window. |
| Ops log | **Audit trail** of every state change, persisted to PostgreSQL. |
| Your tracking card | A private view of your own letter, unlocked by a secret tracking code. |

## Architecture

```mermaid
flowchart TD
    UI["React + TypeScript<br/>(Vite, Tailwind, Motion)"]
    API["Minimal APIs<br/>validation · ProblemDetails · rate limiting"]
    HUB["SignalR hub<br/>typed, read-only"]
    ENG["Workshop engine<br/>queues · workers · breakers · storm<br/>(pure C#, no I/O)"]
    LOOP["WorkshopLoop<br/>BackgroundService, 5 ticks/s"]
    BUF["Bounded channel"]
    WR["PersistenceWriter<br/>batched upserts · Polly retries · retention"]
    DB[("PostgreSQL<br/>EF Core migrations")]
    BOOT["WorkshopBootstrapper<br/>migrate + restore unfinished work"]

    UI -- "REST: send letter, storm, rescue" --> API
    API --> ENG
    LOOP -- "Tick()" --> ENG
    LOOP -- "snapshot every 500 ms" --> HUB
    HUB -- "push" --> UI
    LOOP -- "changes" --> BUF --> WR --> DB
    BOOT -- "on startup" --> DB
    BOOT --> ENG
```

### Design decisions

- **The engine is pure and deterministic.** `WorkshopEngine` has no I/O. Time comes from `TimeProvider` and
  randomness from an injected `Random`, so tests drive it with `FakeTimeProvider` and a fixed seed and can
  assert on exact failure, backoff and circuit-breaker behavior.
- **Write-behind persistence.** The simulation never waits on the database. It hands its changes to a bounded
  `Channel<T>`; a background writer batches them once a second into one transaction and retries transient
  errors with Polly. The channel is bounded so a database outage cannot grow memory without limit.
- **Crash recovery.** On startup the bootstrapper applies migrations and puts every unfinished order back at
  its station, so a restart or redeploy loses no gifts.
- **Full snapshots over SignalR.** The server pushes the whole floor twice a second instead of deltas.
  The payload is small, clients never drift out of sync, and a reconnect needs no reconciliation.
- **Commands over HTTP, not over the hub.** The hub is read-only. Every write goes through rate-limited,
  validated HTTP endpoints that return RFC 9457 problem details.
- **Privacy by default.** Public payloads carry only a first-name initial and a city chosen from a fixed list,
  so nothing a visitor types is ever shown to anyone else. The sender reads their own letter with a random
  128-bit tracking code. Visitor letters are deleted after 7 days.
- **Cheap to host.** The floor pauses when nobody has been watching for a minute.

### How it would scale out

This runs as a single instance on purpose: the engine holds live state in memory. To run several instances
I would move the station queues into the database (`SELECT … FOR UPDATE SKIP LOCKED`) or a broker such as
Azure Service Bus, add a SignalR backplane (Azure SignalR Service or Redis), and elect one instance to run the
timers. The engine's public surface (`Accept`, `Tick`, `TakeChanges`, `Snapshot`) was shaped so that swap
stays local to the hosting layer.

## Run it locally

Requirements: .NET 10 SDK and Node.js 22.

```bash
# Terminal 1: API on http://localhost:5210 (SQLite file, no setup needed)
dotnet run --project src/NorthPole.Api

# Terminal 2: web app with hot reload on http://localhost:5173
cd web
npm install
npm run dev
```

Interactive API docs (OpenAPI + Scalar) are at `/docs`, and the health check is at `/health`.

### Use PostgreSQL

```bash
export Database__Provider=Postgres
export Database__ConnectionString="Host=localhost;Database=northpole;Username=...;Password=..."
dotnet run --project src/NorthPole.Api
```

Migrations are applied automatically at startup. SQLite is used for local runs and tests; PostgreSQL in
production and in CI.

### Docker

```bash
docker build -t north-pole-mission-control .
docker run -p 8080:8080 north-pole-mission-control
```

The image builds the React app, publishes the API with the app inside it, and runs as a non-root user.

## Hosting

The live demo runs on Cloudflare (see [`deploy/cloudflare`](deploy/cloudflare)):

- **Cloudflare Pages** serves the React app. Pages Functions forward `/api`, `/hubs`, `/docs` and `/health`
  to the API through a service binding, and pass the visitor's real IP on for per-client rate limiting.
- **A Worker** runs the ASP.NET Core image as a **Cloudflare Container**: one instance, because the engine
  keeps live state in memory. The container sleeps after 15 minutes without visitors and wakes on the next request.
- The image is built with the .NET SDK's built-in container support (`dotnet publish -t:PublishContainer`),
  so no Dockerfile or Docker daemon is needed to ship it.
- The demo stores data in SQLite inside the container, so it starts empty after a long sleep or a redeploy.
  Point `Database__Provider` and `Database__ConnectionString` at PostgreSQL to keep data for good.

```bash
cd deploy/cloudflare
npm ci
npx wrangler login
npm run deploy
```

## Tests

```bash
dotnet test
```

- **Engine:** flow through every station, priority ordering, backoff, dead-lettering, auto-rescue, circuit
  breaker, storm cooldown, crash recovery, and a check that public data never contains names or wishes.
- **Building blocks:** circuit breaker state machine, wish classification in English and Spanish, input
  validation.
- **API (in-memory server):** validation errors, tracking codes, 404s, conflicts, rate limiting and the
  SignalR hub.
- **PostgreSQL:** migrations and a full round trip against a real database. Runs in CI against a
  `postgres:17` service container, or locally when `NORTHPOLE_TEST_POSTGRES` is set.

CI also checks that the EF Core migrations match the model, lints and builds the web app, and builds the
container image.

## Project layout

```
src/
  NorthPole.Core/        Domain and simulation engine. No ASP.NET or EF dependency.
    Workshop/            Engine, stations, circuit breaker, events, snapshots
    Catalog/             Toy classifier, city list, sample letters
  NorthPole.Api/         ASP.NET Core host
    Endpoints/           Minimal API endpoints and contracts
    Workshop/            Hosted services, SignalR hub, persistence writer
    Data/                EF Core context, provider setup, migrations
tests/NorthPole.Tests/   xUnit: unit, integration and PostgreSQL tests
web/                     React + TypeScript single-page app
```

## API

| Method | Route | Purpose |
| --- | --- | --- |
| `GET` | `/api/cities` | Cities a letter can come from |
| `POST` | `/api/letters` | Send a letter (rate-limited) → `201` with a tracking code |
| `GET` | `/api/letters/{trackingCode}` | Your letter's live status and history |
| `GET` | `/api/workshop` | Full workshop snapshot |
| `POST` | `/api/workshop/storm` | Start a blizzard (`409` during cooldown) |
| `POST` | `/api/workshop/help-desk/{orderId}/rescue` | Replay a dead-lettered gift |
| `WS` | `/hubs/workshop` | SignalR stream of `Frame` messages |

---

Built by **Angel Fabian Solares**, Senior Full-Stack Engineer (React · TypeScript · C#/.NET ·
AWS · Azure). [LinkedIn](https://www.linkedin.com/in/angel-fabian-5a99a855)

All characters, art and text are original. Background letters are simulated.
