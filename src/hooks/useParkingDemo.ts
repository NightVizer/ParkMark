import { useState } from 'react'
import { createParkingPlaces } from '@/entities/parkingMocks'
import { isManaged } from '@/entities/parking'
import type {
  Employee,
  ParkingDialog,
  ParkingPlace,
  ParkingRole,
  ParkingSession,
} from '@/entities/parking'

export function useParkingDemo(role: ParkingRole, currentUser: Employee) {
  const [places, setPlaces] = useState(createParkingPlaces)
  const [floor, setCurrentFloor] = useState(1)
  const [session, setSession] = useState<ParkingSession>({ state: 'available' })
  const [dialog, setDialog] = useState<ParkingDialog>(null)
  const [notice, setNotice] = useState<{ message: string } | null>(null)
  const [history, setHistory] = useState<{ placeId: string; reason: string; at: number }[]>([])
  const selectedPlace =
    dialog && 'placeId' in dialog ? places.find((place) => place.id === dialog.placeId) : undefined
  const ownPlace =
    session.state === 'parked' ? places.find((place) => place.id === session.placeId) : undefined
  const canOccupyManually =
    role === 'employee' &&
    session.state === 'available' &&
    !!selectedPlace &&
    isManaged(selectedPlace) &&
    !getOccupancyIssue(selectedPlace, currentUser)

  function setFloor(value: number | string) {
    const nextFloor = Number(value)
    if (Number.isSafeInteger(nextFloor)) setCurrentFloor(nextFloor)
  }

  function showNotice(message: string) {
    setNotice({ message })
  }
  function closeDialog() {
    setDialog(null)
  }
  function updatePlace(id: string, patch: Partial<ParkingPlace>) {
    setPlaces((previous) =>
      previous.map((place) =>
        place.id === id ? { ...place, ...patch, updatedAt: Date.now() } : place,
      ),
    )
  }
  function reserve() {
    if (session.state !== 'available') return
    if (
      !places.some(
        (place) => isManaged(place) && place.kind !== 'accessible' && place.status === 'free',
      )
    ) {
      showNotice('Свободных мест нет. Попробуйте позже.')
      return
    }
    setSession({ state: 'booked' })
    setNotice(null)
  }
  function arrive() {
    if (session.state !== 'booked') return
    const place =
      places.find(
        (item) => item.floor === floor && item.status === 'free' && item.kind === 'regular',
      ) ?? places.find((item) => item.status === 'free' && item.kind === 'regular')
    if (!place) {
      showNotice('Свободное место пока не назначено. Попробуйте ещё раз позже.')
      return
    }
    updatePlace(place.id, { status: 'occupied', employee: currentUser })
    setSession({ state: 'parked', placeId: place.id })
    setFloor(place.floor)
    setNotice(null)
  }
  function getOccupancyIssue(place: ParkingPlace, employee: Employee) {
    if (place.status !== 'free') return 'conflict'
    if (place.kind === 'accessible' && !employee.tags?.includes('Disability')) return 'restricted'
    if (places.some((item) => item.employee?.id === employee.id && item.status === 'occupied')) {
      return 'alreadyParked'
    }
    return null
  }
  function occupy(employee: Employee = currentUser) {
    if (!selectedPlace || !isManaged(selectedPlace)) return
    if (role === 'employee' && (employee.id !== currentUser.id || session.state !== 'available'))
      return
    if (employee.id === currentUser.id && session.state === 'parked') return
    const issue = getOccupancyIssue(selectedPlace, employee)
    if (issue === 'alreadyParked') {
      showNotice('У сотрудника уже есть занятое место. Сначала освободите его.')
      closeDialog()
      return
    }
    if (issue) {
      setDialog({
        type: issue === 'conflict' && dialog?.type === 'manual' ? 'manualConflict' : issue,
        placeId: selectedPlace.id,
      })
      return
    }
    updatePlace(selectedPlace.id, { status: 'occupied', employee })
    if (employee.id === currentUser.id) setSession({ state: 'parked', placeId: selectedPlace.id })
    showNotice(
      employee.id === currentUser.id
        ? 'Место занято'
        : `Место №${selectedPlace.number} временно назначено сотруднику`,
    )
    closeDialog()
  }
  function release() {
    if (role !== 'admin' && selectedPlace?.id !== ownPlace?.id) return
    if (!selectedPlace || !isManaged(selectedPlace)) return
    updatePlace(selectedPlace.id, {
      status: selectedPlace.status === 'closed' ? 'closed' : 'free',
      employee: undefined,
    })
    if (ownPlace?.id === selectedPlace.id) setSession({ state: 'available' })
    showNotice(dialog?.type === 'cancel' ? 'Бронь отменена' : 'Место освобождено')
    closeDialog()
  }
  function cancelOwn() {
    setSession({ state: 'available' })
    showNotice('Бронь отменена')
    closeDialog()
  }
  function changeAvailability(reason: string) {
    if (role !== 'admin' || !selectedPlace || !isManaged(selectedPlace) || !reason.trim()) return
    const reopen = dialog?.type === 'reopen'
    const employee = selectedPlace.status === 'reserved' ? undefined : selectedPlace.employee
    updatePlace(selectedPlace.id, {
      status: reopen ? (employee ? 'occupied' : 'free') : 'closed',
      reason: reopen ? undefined : reason,
      employee,
    })
    if (!reopen)
      setHistory((previous) => [...previous, { placeId: selectedPlace.id, reason, at: Date.now() }])
    showNotice(`Место №${selectedPlace.number} ${reopen ? 'открыто' : 'закрыто'}`)
    closeDialog()
  }
  function releaseAll() {
    if (role !== 'admin') return
    setPlaces((previous) =>
      previous.map((place) =>
        isManaged(place) &&
        (place.status === 'occupied' || (place.status === 'closed' && place.employee))
          ? {
              ...place,
              status: place.status === 'closed' ? 'closed' : 'free',
              employee: undefined,
              updatedAt: Date.now(),
            }
          : place,
      ),
    )
    if (session.state === 'parked') setSession({ state: 'available' })
    showNotice('Места освобождены')
    closeDialog()
  }
  return {
    places,
    floor,
    setFloor,
    role,
    currentUser,
    session,
    dialog,
    setDialog,
    closeDialog,
    selectedPlace,
    ownPlace,
    canOccupyManually,
    notice,
    clearNotice: () => setNotice(null),
    history,
    reserve,
    arrive,
    occupy,
    release,
    cancelOwn,
    changeAvailability,
    releaseAll,
  }
}
export type ParkingController = ReturnType<typeof useParkingDemo>
