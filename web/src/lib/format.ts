import type { Stage } from './types'

export const STAGE_LABEL: Record<Stage, string> = {
  Sorting: 'Letter Sorting',
  Design: 'Design Studio',
  Build: 'Assembly Line',
  Paint: 'Paint Shop',
  Wrap: 'Wrapping',
  QualityCheck: 'Quality Check',
  SleighLoaded: 'On the sleigh',
  HelpDesk: 'Help Desk',
}

export const STAGE_ICON: Record<Stage, string> = {
  Sorting: '✉️',
  Design: '✏️',
  Build: '🔧',
  Paint: '🖌️',
  Wrap: '🎀',
  QualityCheck: '🔍',
  SleighLoaded: '🛷',
  HelpDesk: '🧯',
}


export function clock(iso: string): string {
  return new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

/** Next December 25 at midnight, local time. */
export function nextChristmas(now = new Date()): Date {
  const year = now.getMonth() === 11 && now.getDate() > 25 ? now.getFullYear() + 1 : now.getFullYear()
  return new Date(year, 11, 25)
}
