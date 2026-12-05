// Mirrors the JSON contracts of NorthPole.Api (camelCase, enums as strings).

export type Stage =
  | 'Sorting'
  | 'Design'
  | 'Build'
  | 'Paint'
  | 'Wrap'
  | 'QualityCheck'
  | 'SleighLoaded'
  | 'HelpDesk'

export const STATIONS: Stage[] = ['Sorting', 'Design', 'Build', 'Paint', 'Wrap', 'QualityCheck']

export type CircuitState = 'Closed' | 'Open' | 'HalfOpen'

export type EventKind =
  | 'LetterReceived'
  | 'TaskCompleted'
  | 'TaskFailed'
  | 'SentToHelpDesk'
  | 'Rescued'
  | 'ReworkRequested'
  | 'LoadedOnSleigh'
  | 'CircuitOpened'
  | 'CircuitHalfOpen'
  | 'CircuitClosed'
  | 'StormStarted'
  | 'StormEnded'

export interface OrderCard {
  id: string
  publicName: string
  city: string
  countryCode: string
  categoryKey: string
  emoji: string
  isVisitor: boolean
  stage: Stage
  parkedFrom: Stage | null
  elfName: string | null
  attempts: number
  retryInSeconds: number | null
}

export interface ElfView {
  name: string
  orderId: string | null
  progress: number
}

export interface StationView {
  stage: Stage
  name: string
  circuit: CircuitState
  queued: number
  processed: number
  isBottleneck: boolean
  elves: ElfView[]
}

export interface WorkshopMetrics {
  inProgress: number
  loadedTotal: number
  throughputPerMinute: number
  averageCycleSeconds: number
  failureRatePercent: number
  retriesInWindow: number
  helpDesk: number
  utilizationPercent: number
}

export interface WorkshopSnapshot {
  at: string
  storm: { active: boolean; endsAt: string | null; availableAt: string | null; outage: Stage | null }
  stations: StationView[]
  orders: OrderCard[]
  recentlyLoaded: OrderCard[]
  metrics: WorkshopMetrics
}

export interface WorkshopEvent {
  sequence: number
  at: string
  kind: EventKind
  orderId: string | null
  stage: Stage | null
  elf: string | null
  message: string
}

export interface WorkshopFrame {
  snapshot: WorkshopSnapshot
  events: WorkshopEvent[]
  viewers: number
}

export interface City {
  id: string
  name: string
  countryCode: string
}

export interface LetterReceipt {
  orderId: string
  trackingCode: string
  publicName: string
  city: string
  category: string
  emoji: string
}

export interface TimelineEntry {
  at: string
  kind: EventKind
  stage: Stage | null
  message: string
}

export interface LetterStatus {
  orderId: string
  firstName: string
  wish: string
  city: string
  countryCode: string
  category: string
  emoji: string
  stage: Stage
  parkedFrom: Stage | null
  elf: string | null
  totalRetries: number
  reworkCount: number
  retryInSeconds: number | null
  createdAt: string
  completedAt: string | null
  timeline: TimelineEntry[]
}

export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}
