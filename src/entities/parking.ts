export type ParkingRole = 'employee' | 'admin'
export type PlaceStatus = 'free' | 'occupied' | 'reserved' | 'closed'
export type PlaceKind = 'regular' | 'charging' | 'accessible' | 'public' | 'external'
export type Employee = { id: string; name: string; tags?: string[] }
export type ParkingPlace = {
  id: string
  number: number | string
  floor: number | string
  status: PlaceStatus
  kind: PlaceKind
  updatedAt: number
  employee?: Employee
  heldBookingId?: string
  reason?: string
  isActive?: boolean
  availableForMe?: boolean
  isMine?: boolean
  pendingSync?: boolean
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
        | 'reopen'
        | 'manual'
        | 'restricted'
        | 'conflict'
        | 'manualConflict'
      placeId: string
    }
  | { type: 'cancelOwn' | 'releaseAll' }
  | null
export type ParkingActionDialog =
  | {
      type: 'info' | 'manual' | 'restricted' | 'conflict' | 'manualConflict' | 'release'
      placeId: string
    }
  | { type: 'cancelOwn'; bookingId: string }
  | { type: 'releaseAll' }
  | null
export type ParkingApiDialog =
  | ParkingActionDialog
  | { type: 'adminCancel'; placeId: string; bookingId: string }
  | { type: 'assign' | 'adminRelease' | 'close' | 'reopen'; placeId: string }

export type AdminParkingAction =
  | { type: 'assign'; targetUserId?: string }
  | { type: 'release'; doNotAskOwner: boolean }
  | { type: 'close' | 'reopen' }

export type ParkingActionsController = {
  places: ParkingPlace[]
  floor: number | string
  setFloor: (floor: number | string) => void
  role: ParkingRole
  session: ParkingSession
  ownPlace?: ParkingPlace
  selectedPlace?: ParkingPlace
  highlightedPlace?: ParkingPlace
  pendingArrival?: { spotId: string }
  setDialog: (dialog: ParkingActionDialog) => void
  notice: { message: string } | null
  clearNotice: () => void
  reserve: () => void
  arrive: () => void
}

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
