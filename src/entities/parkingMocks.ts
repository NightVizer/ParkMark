import type { Employee, ParkingPlace } from './parking'
import { parkingPlan, placeKind } from './parkingPlan'

export const employees: Employee[] = [
  { id: '1001', name: 'Смирнов Алексей Викторович' },
  { id: '1002', name: 'Иванова Мария Сергеевна' },
  { id: '1003', name: 'Петров Дмитрий Андреевич' },
  { id: '1004', name: 'Соколов Илья Павлович' },
]
export const floors = [1, 2, 3]
const occupied = new Set([
  2, 5, 11, 16, 20, 23, 28, 34, 39, 45, 49, 54, 58, 63, 69, 74, 83, 86, 90, 94,
])

export function createParkingPlaces(): ParkingPlace[] {
  const updatedAt = Date.now() - 120_000
  return floors.flatMap((floor) =>
    parkingPlan.map((_, index): ParkingPlace => {
      const number = index + 1
      const place = {
        id: `${floor}-${number}`,
        number,
        floor,
        updatedAt,
        kind: placeKind(number),
      }
      if (floor === 2 && number === 3) {
        return { ...place, status: 'closed', reason: 'Технические работы' }
      }
      if (floor === 2 && number === 4) {
        return { ...place, status: 'reserved', employee: employees[2] }
      }
      if (occupied.has(number)) return { ...place, status: 'occupied', employee: employees[3] }
      return { ...place, status: 'free' }
    }),
  )
}
