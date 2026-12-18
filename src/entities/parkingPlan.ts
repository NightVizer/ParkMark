import type { PlaceKind } from './parking'

export const planWidth = 1000
export const planHeight = 560

function row(top: number, positions: number[]) {
  return positions.map((left) => ({ left, top, angle: 0 }))
}

function wing(left: number, top: number, count: number) {
  return Array.from({ length: count }, (_, index) => ({
    left: left + index * 9.17,
    top: top + index * 24.59,
    angle: 69.55,
  }))
}

const leftRow = [64.66, 89.72, 114.88, 143.5, 168.67, 193.94, 229.8]
const rightRow = [428.62, 460.59, 485.86, 511.35, 540.08, 565.46, 590.73, 619.57, 644.95]

export const parkingPlan = [
  ...row(172.41, [...leftRow, 262.3, 287.47, ...rightRow]),
  ...row(288.51, [...leftRow, 313.71, ...rightRow, 670.22]),
  ...row(346.73, [...leftRow.slice(1), ...rightRow, 670.22]),
  ...row(464.77, [
    ...leftRow,
    262.3,
    287.47,
    312.85,
    341.79,
    367.17,
    392.55,
    ...rightRow.slice(0, 7),
    644.95,
    670.22,
    699.16,
    724.54,
    749.92,
    778.54,
    803.82,
    829.09,
    857.82,
  ]),
  ...wing(685.67, 138.51, 6),
  ...wing(796.58, 95.63, 5),
  ...wing(852.1, 244.35, 7),
]

export function getPlanNumber(number: string | number, floor: string | number) {
  const raw = String(number)
  const prefix = `${floor}-`
  const local = raw.startsWith(prefix) ? raw.slice(prefix.length) : raw
  if (!/^\d+$/.test(local)) return undefined
  const index = Number(local)
  return index >= 1 && index <= parkingPlan.length ? index : undefined
}

export function placeKind(number: number): PlaceKind {
  if ([7, 8, 9, 70, 71, 72].includes(number)) return 'charging'
  if ([25, 26, 51, 52].includes(number)) return 'accessible'
  if (number >= 64 && number <= 68) return 'external'
  if ((number >= 75 && number <= 81) || (number >= 95 && number <= 99)) return 'public'
  return 'regular'
}
