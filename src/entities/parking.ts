export type ParkingRole = 'employee' | 'admin'
export type PlaceStatus = 'free' | 'occupied' | 'reserved' | 'closed'
export type PlaceKind = 'regular' | 'charging' | 'accessible' | 'public' | 'external'
export type Employee = { id: string; name: string; tags?: string[] }
export type ParkingPlace = {
  id: string
  number: number
  floor: number
  status: PlaceStatus
  kind: PlaceKind
  updatedAt: number
  employee?: Employee
  reason?: string
}
export type ParkingSession =
  { state: 'available' } | { state: 'booked' } | { state: 'parked'; placeId: string }
export type ParkingDialog =
  | {
      type:
        | 'info'
        | 'assign'
        | 'release'
        | 'cancel'
        | 'close'
        | 'manual'
        | 'restricted'
        | 'conflict'
        | 'manualConflict'
      placeId: string
    }
  | { type: 'cancelOwn' | 'releaseAll' }
  | null

export const statusLabels: Record<PlaceStatus, string> = {
  free: 'Свободно',
  occupied: 'Занято',
  reserved: 'Забронировано',
  closed: 'Временно недоступно',
}
export const placeDescriptions: Record<PlaceKind, { title: string; description: string }> = {
  regular: { title: 'Обычное место', description: 'Парковочное место компании.' },
  charging: {
    title: 'Место с зарядкой',
    description:
      'Значок молнии обозначает электрозарядку. При назначении приоритет у сотрудников с электромобилем.',
  },
  accessible: {
    title: 'Место с ограничением',
    description: 'Место предназначено для сотрудников с соответствующей меткой доступности.',
  },
  public: {
    title: 'Общественное место',
    description:
      'Статус этого места не отслеживается. Бронирование и назначение через приложение недоступны.',
  },
  external: {
    title: 'Место другой компании',
    description:
      'Серым обозначено место, которым наша компания не управляет. Его актуальный статус неизвестен.',
  },
}
export function isManaged(place: ParkingPlace) {
  return place.kind !== 'public' && place.kind !== 'external'
}
