import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  arriveAtParking,
  cancelBooking,
  changeSpotOccupancy,
  createBooking,
  getParkingMap,
  releaseAllSpots,
} from '@/api/parking'
import { apiErrorMessage } from '@/api/client'
import type { Profile } from '@/entities/profile'
import { isManaged } from '@/entities/parking'
import type { Employee, ParkingActionDialog, ParkingRole, ParkingSession } from '@/entities/parking'

const mapKey = ['parking', 'map'] as const

export function useParkingApi(profile: Profile, isAdmin: boolean) {
  const queryClient = useQueryClient()
  const mapQuery = useQuery({
    queryKey: mapKey,
    queryFn: ({ signal }) => getParkingMap(signal),
  })
  const [selectedFloor, setSelectedFloor] = useState<number | string | null>(null)
  const [dialog, setDialog] = useState<ParkingActionDialog>(null)
  const [manualSelection, setManualSelection] = useState(false)
  const [notice, setNotice] = useState('')

  const currentUser: Employee = {
    id: profile.employeeId,
    name: [profile.lastName, profile.firstName, profile.middleName].filter(Boolean).join(' '),
  }
  const floors = mapQuery.data?.floors.map((floor) => floor.number) ?? []
  const floor = floors.find((value) => String(value) === String(selectedFloor)) ?? floors[0] ?? ''
  const places = useMemo(
    () => mapQuery.data?.floors.flatMap((item) => item.spots) ?? [],
    [mapQuery.data],
  )
  const role: ParkingRole = isAdmin ? 'admin' : 'employee'
  const booking = mapQuery.data?.my.booking ?? null
  const occupiedSpot = mapQuery.data?.my.occupiedSpot ?? null
  const session: ParkingSession = occupiedSpot
    ? { state: 'parked', placeId: occupiedSpot.spotId }
    : booking
      ? { state: 'booked' }
      : { state: 'available' }
  const ownPlace = occupiedSpot
    ? places.find((place) => place.id === occupiedSpot.spotId)
    : undefined
  const ownPlaceWithUser =
    ownPlace && ownPlace.isMine && !ownPlace.employee
      ? { ...ownPlace, employee: currentUser }
      : ownPlace
  const selectedPlace =
    dialog && 'placeId' in dialog ? places.find((place) => place.id === dialog.placeId) : undefined

  function invalidateMap() {
    return queryClient.invalidateQueries({ queryKey: mapKey })
  }

  const bookingMutation = useMutation({
    mutationFn: createBooking,
    onSuccess: async () => {
      setDialog(null)
      setManualSelection(false)
      setNotice('Место забронировано')
      await invalidateMap()
    },
    onError: (error: unknown) => setNotice(apiErrorMessage(error)),
  })
  const arriveMutation = useMutation({
    mutationFn: arriveAtParking,
    onSuccess: async () => {
      setDialog(null)
      setNotice('Прибытие подтверждено')
      await invalidateMap()
    },
    onError: (error: unknown) => setNotice(apiErrorMessage(error)),
  })
  const cancelMutation = useMutation({
    mutationFn: cancelBooking,
    onSuccess: async () => {
      setDialog(null)
      setNotice('Бронь отменена')
      await invalidateMap()
    },
    onError: (error: unknown) => setNotice(apiErrorMessage(error)),
  })
  const occupancyMutation = useMutation({
    mutationFn: ({ spotId, action }: { spotId: string; action: 'occupy' | 'release' }) =>
      changeSpotOccupancy(spotId, action),
    onSuccess: async (result, variables) => {
      setDialog(null)
      setManualSelection(false)
      setNotice(
        result === 'Accepted'
          ? variables.action === 'occupy'
            ? 'Место занято'
            : 'Место освобождено'
          : result === 'Conflict'
            ? 'Состояние места изменилось. Карта обновлена.'
            : 'Сервер отклонил действие. Карта обновлена.',
      )
      await invalidateMap()
    },
    onError: (error: unknown) => setNotice(apiErrorMessage(error)),
  })
  const releaseAllMutation = useMutation({
    mutationFn: releaseAllSpots,
    onSuccess: async (releasedCount) => {
      setDialog(null)
      setNotice(`Освобождено мест: ${releasedCount}`)
      await invalidateMap()
    },
    onError: (error: unknown) => setNotice(apiErrorMessage(error)),
  })

  function reserve() {
    if (session.state !== 'available') return
    setNotice('')
    bookingMutation.mutate()
  }

  function arrive() {
    if (!booking) {
      setNotice('Текущая бронь не найдена. Обновите карту.')
      return
    }
    setNotice('')
    arriveMutation.mutate(booking.id)
  }

  function cancelOwn() {
    if (!booking) {
      setNotice('Текущая бронь не найдена. Обновите карту.')
      return
    }
    setNotice('')
    cancelMutation.mutate(booking.id)
  }

  function selectManual(id: string) {
    const place = places.find((item) => item.id === id)
    if (!place || !isManaged(place) || session.state === 'parked') return
    if (place.status !== 'free') {
      setDialog({ type: 'manualConflict', placeId: id })
      return
    }
    if (place.availableForMe === false) {
      setDialog({ type: 'restricted', placeId: id })
      return
    }
    setDialog({ type: 'manual', placeId: id })
  }

  function occupy() {
    if (!selectedPlace) {
      setNotice('Выберите парковочное место.')
      return
    }
    setNotice('')
    occupancyMutation.mutate({ spotId: selectedPlace.id, action: 'occupy' })
  }

  function release() {
    const spotId = selectedPlace?.id ?? occupiedSpot?.spotId
    if (!spotId) {
      setNotice('Ваше занятое место не найдено. Обновите карту.')
      return
    }
    setNotice('')
    occupancyMutation.mutate({ spotId, action: 'release' })
  }

  function releaseAll() {
    if (!isAdmin) return
    setNotice('')
    releaseAllMutation.mutate()
  }

  return {
    map: mapQuery.data,
    loading: mapQuery.isPending,
    error: mapQuery.isError ? apiErrorMessage(mapQuery.error) : '',
    retry: () => void mapQuery.refetch(),
    updatedAt: mapQuery.data?.serverTime ?? 0,
    places,
    floors,
    floor,
    setFloor: setSelectedFloor,
    role,
    currentUser,
    session,
    dialog,
    setDialog,
    closeDialog: () => setDialog(null),
    selectedPlace,
    ownPlace: ownPlaceWithUser,
    manualSelection,
    setManualSelection,
    notice,
    history: [] as { placeId: string; reason: string; at: number }[],
    reserve,
    arrive,
    selectManual,
    occupy,
    release,
    cancelOwn,
    releaseAll,
  }
}

export type ParkingApiController = ReturnType<typeof useParkingApi>
