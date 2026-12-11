import { useState } from 'react'
import { createParkingPlaces, employees } from '@/entities/parkingMocks'
import { isManaged } from '@/entities/parking'
import type {
  Employee,
  ParkingDialog,
  ParkingPlace,
  ParkingRole,
  ParkingSession,
} from '@/entities/parking'

export function useParkingDemo() {
  const [places, setPlaces] = useState(createParkingPlaces)
  const [floor, setFloor] = useState(1)
  const [role, setRole] = useState<ParkingRole>('employee')
  const [session, setSession] = useState<ParkingSession>({ state: 'available' })
  const [dialog, setDialog] = useState<ParkingDialog>(null)
  const [manualSelection, setManualSelection] = useState(false)
  const [notice, setNotice] = useState('')
  const [history, setHistory] = useState<{ placeId: string; reason: string; at: number }[]>([])
  const currentUser = role === 'admin' ? employees[0] : employees[1]
  const selectedPlace =
    dialog && 'placeId' in dialog ? places.find((place) => place.id === dialog.placeId) : undefined
  const ownPlace =
    session.state === 'parked' ? places.find((place) => place.id === session.placeId) : undefined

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
      setNotice('Свободных мест нет. Попробуйте позже.')
      return
    }
    setSession({ state: 'booked' })
    setManualSelection(false)
    setNotice('')
  }
  function arrive() {
    if (session.state !== 'booked') return
    const place =
      places.find(
        (item) => item.floor === floor && item.status === 'free' && item.kind === 'regular',
      ) ?? places.find((item) => item.status === 'free' && item.kind === 'regular')
    if (!place) {
      setNotice('Свободное место пока не назначено. Попробуйте ещё раз позже.')
      return
    }
    updatePlace(place.id, { status: 'occupied', employee: currentUser })
    setSession({ state: 'parked', placeId: place.id })
    setFloor(place.floor)
    setNotice('')
  }
  function selectManual(id: string) {
    const place = places.find((item) => item.id === id)
    if (!place || !isManaged(place) || session.state === 'parked') return
    setDialog({
      type:
        place.kind === 'accessible'
          ? 'restricted'
          : place.status !== 'free'
            ? 'manualConflict'
            : 'manual',
      placeId: id,
    })
  }
  function occupy(employee: Employee = currentUser) {
    if (!selectedPlace || !isManaged(selectedPlace)) return
    if (employee.id === currentUser.id && session.state === 'parked') return
    if (selectedPlace.status !== 'free') {
      setDialog({
        type: dialog?.type === 'manual' ? 'manualConflict' : 'conflict',
        placeId: selectedPlace.id,
      })
      return
    }
    if (selectedPlace.kind === 'accessible') {
      setDialog({ type: 'restricted', placeId: selectedPlace.id })
      return
    }
    if (places.some((place) => place.employee?.id === employee.id && place.status === 'occupied')) {
      setNotice('У сотрудника уже есть занятое место. Сначала освободите его.')
      closeDialog()
      return
    }
    updatePlace(selectedPlace.id, { status: 'occupied', employee })
    if (employee.id === currentUser.id) setSession({ state: 'parked', placeId: selectedPlace.id })
    setNotice(
      employee.id === currentUser.id
        ? 'Место занято'
        : `Место №${selectedPlace.number} временно назначено сотруднику`,
    )
    setManualSelection(false)
    closeDialog()
  }
  function release() {
    if (!selectedPlace || !isManaged(selectedPlace)) return
    updatePlace(selectedPlace.id, { status: 'free', employee: undefined })
    if (ownPlace?.id === selectedPlace.id) setSession({ state: 'available' })
    setNotice(dialog?.type === 'cancel' ? 'Бронь отменена' : 'Место освобождено')
    closeDialog()
  }
  function cancelOwn() {
    setSession({ state: 'available' })
    setNotice('Бронь отменена')
    closeDialog()
  }
  function closePlace(reason: string) {
    if (role !== 'admin' || !selectedPlace || !isManaged(selectedPlace) || !reason.trim()) return
    updatePlace(selectedPlace.id, { status: 'closed', reason, employee: undefined })
    setHistory((previous) => [...previous, { placeId: selectedPlace.id, reason, at: Date.now() }])
    if (ownPlace?.id === selectedPlace.id) setSession({ state: 'available' })
    setNotice(`Место №${selectedPlace.number} закрыто`)
    closeDialog()
  }
  function releaseAll() {
    if (role !== 'admin') return
    setPlaces((previous) =>
      previous.map((place) =>
        isManaged(place) && (place.status === 'occupied' || place.status === 'reserved')
          ? { ...place, status: 'free', employee: undefined, updatedAt: Date.now() }
          : place,
      ),
    )
    setSession({ state: 'available' })
    setNotice('Места освобождены, брони отменены')
    closeDialog()
  }
  function changeRole(next: ParkingRole) {
    setRole(next)
    setPlaces(createParkingPlaces())
    setSession({ state: 'available' })
    setManualSelection(false)
    setNotice('')
    closeDialog()
    setHistory([])
  }
  return {
    places,
    floor,
    setFloor,
    role,
    changeRole,
    currentUser,
    session,
    dialog,
    setDialog,
    closeDialog,
    selectedPlace,
    ownPlace,
    manualSelection,
    setManualSelection,
    notice,
    history,
    reserve,
    arrive,
    selectManual,
    occupy,
    release,
    cancelOwn,
    closePlace,
    releaseAll,
  }
}
export type ParkingController = ReturnType<typeof useParkingDemo>
