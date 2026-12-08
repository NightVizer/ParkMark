import type { Employee, ParkingPlace } from './parking'

export const employees: Employee[] = [
  { id: '1001', name: 'Смирнов Алексей Викторович' },
  { id: '1002', name: 'Иванова Мария Сергеевна' },
  { id: '1003', name: 'Петров Дмитрий Андреевич' },
  { id: '1004', name: 'Соколов Илья Павлович' },
]
export const floors = [1, 2, 3]
export function createParkingPlaces(): ParkingPlace[] {
  return floors.flatMap((floor) =>
    Array.from({ length: 10 }, (_, index): ParkingPlace => {
      const number = index + 1
      return {
        id: `${floor}-${number}`,
        number,
        floor,
        updatedAt: Date.now() - 120_000,
        status:
          number === 2 || number === 7
            ? 'occupied'
            : number === 9
              ? 'reserved'
              : number === 8
                ? 'closed'
                : 'free',
        kind:
          number === 1
            ? 'accessible'
            : number === 5
              ? 'charging'
              : number === 4
                ? 'external'
                : number === 10
                  ? 'public'
                  : 'regular',
        employee:
          number === 2 || number === 7 ? employees[3] : number === 9 ? employees[2] : undefined,
        reason: number === 8 ? 'Технические работы' : undefined,
      }
    }),
  )
}
