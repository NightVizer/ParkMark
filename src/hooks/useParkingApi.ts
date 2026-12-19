import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  arriveAtParking,
  cancelBooking,
  changeSpotOccupancy,
  createBooking,
  parkingMapKey,
} from '@/api/parking'
import { ApiError, apiErrorMessage } from '@/api/client'
import type { Notification } from '@/entities/notification'
import type { Profile } from '@/entities/profile'
import { isManaged } from '@/entities/parking'
import type {
  AdminParkingAction,
  Employee,
  ParkingApiDialog,
  ParkingRole,
  ParkingSession,
} from '@/entities/parking'
import { useAdminParkingAction } from './useAdminParkingAction'
import { useParkingRealtime } from './useParkingRealtime'

export function useParkingApi(
  profile: Profile,
  isAdmin: boolean,
  notificationSpot?: Notification['spot'],
) {
  const queryClient = useQueryClient()
  const { mapQuery, warning } = useParkingRealtime()
  const [selectedFloor, setSelectedFloor] = useState<number | string | null>(null)
  const [dialog, setDialog] = useState<ParkingApiDialog>(null)
  const [notice, setNotice] = useState<{ message: string } | null>(null)

  const currentUser: Employee = {
    id: profile.employeeId,
    name: [profile.lastName, profile.firstName, profile.middleName].filter(Boolean).join(' '),
  }
  const floors = mapQuery.data?.floors.map((floor) => floor.number) ?? []
  const places = useMemo(
    () => mapQuery.data?.floors.flatMap((item) => item.spots) ?? [],
    [mapQuery.data],
  )
  const target = selectedFloor === null ? notificationSpot : null
  const highlightedPlace = target
    ? places.find((place) =>
        target.spotId
          ? place.id === target.spotId
          : place.floor === target.floorNumber && place.number === target.number,
      )
    : undefined
  const highlightedFloor = highlightedPlace?.floor
  const floor =
    highlightedFloor ??
    floors.find((value) => String(value) === String(selectedFloor)) ??
    floors[0] ??
    ''

  useEffect(() => {
    if (highlightedFloor === undefined) return
    const dismissHighlight = () => setSelectedFloor(highlightedFloor)
    document.addEventListener('pointerdown', dismissHighlight, { capture: true, once: true })
    return () => document.removeEventListener('pointerdown', dismissHighlight, true)
  }, [highlightedFloor])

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
  const canOccupyManually =
    role === 'employee' &&
    session.state === 'available' &&
    !!selectedPlace &&
    isManaged(selectedPlace) &&
    selectedPlace.status === 'free' &&
    selectedPlace.availableForMe &&
    !selectedPlace.isMine

  function showNotice(message: string) {
    setNotice({ message })
  }

  function handleError(error: unknown) {
    setDialog(null)
    showNotice(apiErrorMessage(error))
  }

  function invalidateMap() {
    return queryClient.invalidateQueries({ queryKey: parkingMapKey })
  }

  const bookingMutation = useMutation({
    mutationFn: createBooking,
    onSuccess: async () => {
      setDialog(null)
      showNotice('Место забронировано')
      await invalidateMap()
    },
    onError: handleError,
  })
  const arriveMutation = useMutation({
    mutationFn: arriveAtParking,
    onSuccess: async () => {
      setDialog(null)
      showNotice('Прибытие подтверждено')
      await invalidateMap()
    },
    onError: handleError,
  })
  const cancelMutation = useMutation({
    mutationFn: cancelBooking,
    onSuccess: async () => {
      setDialog(null)
      showNotice('Бронь отменена')
      await invalidateMap()
    },
    onError: handleError,
  })
  const occupancyMutation = useMutation({
    mutationFn: ({ spotId, action }: { spotId: string; action: 'occupy' | 'release' }) =>
      changeSpotOccupancy(spotId, action),
    onSuccess: async (result, variables) => {
      setDialog(null)
      showNotice(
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
    onError: handleError,
  })
  const admin = useAdminParkingAction((message) => {
    setDialog(null)
    showNotice(message)
  })

  function reserve() {
    if (session.state !== 'available' || bookingMutation.isPending) return
    setNotice(null)
    bookingMutation.mutate()
  }

  function arrive() {
    if (!booking) {
      showNotice('Текущая бронь не найдена. Обновите карту.')
      return
    }
    if (arriveMutation.isPending) return
    setNotice(null)
    arriveMutation.mutate(booking.id)
  }

  function cancelOwn() {
    if (!booking) {
      showNotice('Текущая бронь не найдена. Обновите карту.')
      return
    }
    if (cancelMutation.isPending) return
    setNotice(null)
    cancelMutation.mutate(booking.id)
  }

  function occupy() {
    if (!selectedPlace || occupancyMutation.isPending) return
    if (!canOccupyManually) {
      setDialog({
        type: selectedPlace.status === 'free' ? 'restricted' : 'manualConflict',
        placeId: selectedPlace.id,
      })
      return
    }
    setNotice(null)
    occupancyMutation.mutate({ spotId: selectedPlace.id, action: 'occupy' })
  }

  function release() {
    if (occupancyMutation.isPending) return
    const spotId = occupiedSpot?.spotId
    if (!spotId || spotId !== selectedPlace?.id) {
      setDialog(null)
      showNotice('Ваше занятое место не найдено. Обновите карту.')
      return
    }
    setNotice(null)
    occupancyMutation.mutate({ spotId, action: 'release' })
  }

  function changeSpot(action: AdminParkingAction, reason: string) {
    if (!isAdmin || admin.pending || !selectedPlace || !isManaged(selectedPlace) || !reason.trim())
      return
    setNotice(null)
    admin.submit({ type: 'spot', spotId: selectedPlace.id, action, reason: reason.trim() })
  }

  function releaseAll(reason: string) {
    if (!isAdmin || admin.pending || !reason.trim()) return
    setNotice(null)
    admin.submit({ type: 'releaseAll', reason: reason.trim() })
  }

  function changeDialog(next: ParkingApiDialog) {
    if (admin.pending) return
    if (admin.error) admin.reset()
    setDialog(next)
  }

  return {
    map: mapQuery.data,
    loading: mapQuery.isPending,
    error:
      mapQuery.isLoadingError ||
      (mapQuery.error instanceof ApiError && mapQuery.error.status === 403)
        ? apiErrorMessage(mapQuery.error)
        : '',
    warning:
      target && !highlightedPlace
        ? `Место из уведомления не найдено на карте. ${warning}`.trim()
        : warning,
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
    setDialog: changeDialog,
    closeDialog: () => changeDialog(null),
    adminPending: admin.pending,
    adminError: admin.error,
    changeSpot,
    selectedPlace,
    highlightedPlace,
    ownPlace: ownPlaceWithUser,
    canOccupyManually,
    notice,
    clearNotice: () => setNotice(null),
    history: [] as { placeId: string; reason: string; at: number }[],
    reserve,
    arrive,
    occupy,
    release,
    cancelOwn,
    releaseAll,
  }
}

export type ParkingApiController = ReturnType<typeof useParkingApi>
