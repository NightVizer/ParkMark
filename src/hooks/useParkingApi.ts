import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  arriveAtParking,
  createBooking,
  extendBooking,
  parkingMapKey,
  type ParkingMap,
} from '@/api/parking'
import { ApiError, apiErrorMessage } from '@/api/client'
import type { Notification } from '@/entities/notification'
import type { Profile } from '@/entities/profile'
import { isManaged } from '@/entities/parking'
import type {
  AdminParkingAction,
  Employee,
  ParkingPlace,
  ParkingApiDialog,
  ParkingRole,
  ParkingSession,
} from '@/entities/parking'
import { useAdminParkingAction } from './useAdminParkingAction'
import { useParkingRealtime } from './useParkingRealtime'
import { useOfflineParking } from './useOfflineSync'
import { projectActions, type ManualAction } from '@/entities/offline'
import { recordAction, requestCancellation } from '@/storage/pendingActions'

export function useParkingApi(
  profile: Profile | Pick<Profile, 'id'>,
  isAdmin: boolean,
  notificationSpot?: Notification['spot'],
) {
  const queryClient = useQueryClient()
  const { mapQuery, warning } = useParkingRealtime(profile.id, isAdmin)
  const { offline, local, count } = useOfflineParking()
  const cached = local?.cached
  const canUseCache = offline || count > 0 || mapQuery.isPaused || mapQuery.isError
  const snapshot =
    canUseCache && cached && (!mapQuery.data || cached.receivedAt > mapQuery.data.receivedAt)
      ? cached
      : mapQuery.data
  const map = useMemo(
    () => snapshot && projectActions(snapshot, local?.pending ?? []),
    [snapshot, local?.pending],
  )
  const onlineOnlyDisabled = offline || count > 0 || !local || !mapQuery.data || mapQuery.isError
  const [selectedFloor, setSelectedFloor] = useState<number | string | null>(null)
  const [dialog, setDialog] = useState<ParkingApiDialog>(null)
  if (
    onlineOnlyDisabled &&
    dialog &&
    ['assign', 'close', 'reopen', 'adminRelease', 'releaseAll'].includes(dialog.type)
  )
    setDialog(null)
  const [notice, setNotice] = useState<{ message: string } | null>(null)

  const currentUser: Employee =
    'employeeId' in profile
      ? {
          id: profile.employeeId,
          name: [profile.lastName, profile.firstName, profile.middleName].filter(Boolean).join(' '),
        }
      : { id: '', name: 'Вы' }
  const floors = map?.floors.map((floor) => floor.number) ?? []
  const places = useMemo(() => map?.floors.flatMap((item) => item.spots) ?? [], [map])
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
  const booking = map?.my.booking ?? null
  const cancellation =
    booking && local?.cancellation?.bookingId === booking.id ? local.cancellation.status : undefined
  if (
    dialog?.type === 'cancelOwn' &&
    (dialog.bookingId !== booking?.id || cancellation === 'pending')
  )
    setDialog(null)
  const bookingDeadline =
    map && booking?.deadlineAt != null
      ? map.receivedAt + (booking.deadlineAt - map.serverTime)
      : null
  const occupiedSpot = map?.my.occupiedSpot ?? null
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
  const adminBookingId =
    isAdmin &&
    !onlineOnlyDisabled &&
    selectedPlace?.status === 'reserved' &&
    isManaged(selectedPlace)
      ? selectedPlace.heldBookingId
      : undefined
  if (dialog?.type === 'adminCancel' && dialog.bookingId !== adminBookingId) setDialog(null)
  const canOccupyManually =
    !!local &&
    local.cancellation?.status !== 'pending' &&
    !(offline && local.storageError) &&
    session.state !== 'parked' &&
    !!selectedPlace &&
    isManaged(selectedPlace) &&
    selectedPlace.isActive &&
    (selectedPlace.status === 'reserved' ||
      (selectedPlace.status === 'free' && role === 'employee')) &&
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
  const extendMutation = useMutation({
    mutationFn: extendBooking,
    onSuccess: (extended) => {
      queryClient.setQueryData<ParkingMap>(parkingMapKey, (map) =>
        map?.my.booking?.id === extended.id
          ? { ...map, my: { ...map.my, booking: extended } }
          : map,
      )
      showNotice('Бронь продлена')
    },
    onError: (error) => {
      if (error instanceof ApiError) {
        if (error.code === 'extension_already_used') return showNotice('Вы уже продлили бронь')
        if (error.code === 'extension_not_offered') return showNotice('Продление сейчас недоступно')
        if (error.code === 'booking_not_active' || error.code === 'booking_not_found')
          return showNotice('Бронь больше не действует')
      }
      handleError(error)
    },
    onSettled: () => {
      void invalidateMap()
      void queryClient.invalidateQueries({ queryKey: ['notifications'] })
    },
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
    mutationFn: (bookingId: string) => requestCancellation(profile.id, bookingId),
    onSuccess: async (result) => {
      setDialog(null)
      if (result === 'queued') return
      showNotice('Бронь отменена')
      await invalidateMap()
    },
    onError: (error) => {
      setDialog(null)
      showNotice(
        error instanceof ApiError
          ? apiErrorMessage(error)
          : 'Не удалось сохранить отмену брони. Попробуйте ещё раз.',
      )
      void invalidateMap()
    },
  })
  const occupancyMutation = useMutation({
    mutationFn: ({ place, action }: { place: ParkingPlace; action: ManualAction }) => {
      if (!map) throw new Error('Missing map')
      return recordAction(
        profile.id,
        map.parkingId,
        place,
        action,
        local?.storageError ?? false,
        booking?.id,
      )
    },
    onSuccess: (result, variables) => {
      setDialog(null)
      if (result === 'Accepted')
        showNotice(variables.action === 'Occupy' ? 'Место занято' : 'Место освобождено')
      else if (local?.storageError)
        showNotice('Отметка не принята. Проверьте состояние места на карте.')
    },
    onError: (error, { place, action }) => {
      if (
        action === 'Occupy' &&
        error instanceof ApiError &&
        (error.code === 'spot_not_free' || error.code === 'spot_not_allowed')
      ) {
        setDialog({
          type: error.code === 'spot_not_allowed' ? 'restricted' : 'manualConflict',
          placeId: place.id,
        })
        void invalidateMap()
        return
      }
      setDialog(null)
      showNotice(
        error instanceof ApiError
          ? apiErrorMessage(error)
          : 'Не удалось сохранить отметку на устройстве. Повторите попытку.',
      )
      void invalidateMap()
    },
  })
  const admin = useAdminParkingAction((message) => {
    setDialog(null)
    showNotice(message)
  })

  function reserve() {
    if (onlineOnlyDisabled || session.state !== 'available' || bookingMutation.isPending) return
    setNotice(null)
    bookingMutation.mutate()
  }

  const bookingBusy =
    arriveMutation.isPending || cancelMutation.isPending || extendMutation.isPending
  const bookingActionPending = onlineOnlyDisabled || bookingBusy
  const cancelDisabled =
    bookingBusy ||
    !booking ||
    !local ||
    count > 0 ||
    (offline ? local.storageError : onlineOnlyDisabled)

  function extend() {
    if (!booking?.extensionOffered || bookingActionPending) return
    if (bookingDeadline !== null && Date.now() >= bookingDeadline) {
      void invalidateMap()
      return
    }
    setNotice(null)
    extendMutation.mutate(booking.id)
  }

  function arrive() {
    if (!booking) {
      showNotice('Текущая бронь не найдена. Обновите карту.')
      return
    }
    if (bookingActionPending) return
    setNotice(null)
    arriveMutation.mutate(booking.id)
  }

  function cancelOwn() {
    if (dialog?.type !== 'cancelOwn' || dialog.bookingId !== booking?.id || cancelDisabled) return
    setNotice(null)
    cancelMutation.mutate(dialog.bookingId)
  }

  function occupy() {
    if (!selectedPlace || occupancyMutation.isPending) return
    if (!canOccupyManually) {
      setDialog({
        type:
          selectedPlace.status === 'free' || selectedPlace.status === 'reserved'
            ? 'restricted'
            : 'manualConflict',
        placeId: selectedPlace.id,
      })
      return
    }
    setNotice(null)
    occupancyMutation.mutate({ place: selectedPlace, action: 'Occupy' })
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
    occupancyMutation.mutate({ place: selectedPlace, action: 'Release' })
  }

  function changeSpot(action: AdminParkingAction, reason: string) {
    if (
      onlineOnlyDisabled ||
      !isAdmin ||
      admin.pending ||
      !selectedPlace ||
      !isManaged(selectedPlace) ||
      !reason.trim()
    )
      return
    setNotice(null)
    admin.submit({ type: 'spot', spotId: selectedPlace.id, action, reason: reason.trim() })
  }

  function releaseAll(reason: string) {
    if (onlineOnlyDisabled || !isAdmin || admin.pending || !reason.trim()) return
    setNotice(null)
    admin.submit({ type: 'releaseAll', reason: reason.trim() })
  }

  function cancelAsAdmin() {
    if (dialog?.type !== 'adminCancel' || dialog.bookingId !== adminBookingId || admin.pending)
      return
    setNotice(null)
    admin.submit({ type: 'adminCancel', bookingId: dialog.bookingId })
  }

  function changeDialog(next: ParkingApiDialog) {
    if (admin.pending) return
    if (admin.error) admin.reset()
    setDialog(next)
  }

  return {
    map,
    offline,
    onlineOnlyDisabled,
    manualDisabled: !local || (offline && local.storageError) || occupancyMutation.isPending,
    loading: !map && ((mapQuery.isPending && !offline) || !local),
    error:
      !map && offline
        ? 'Нет связи с сервером. Сохранённой карты пока нет.'
        : (mapQuery.isLoadingError && !map) ||
            (mapQuery.error instanceof ApiError && mapQuery.error.status === 403)
          ? apiErrorMessage(mapQuery.error)
          : '',
    warning:
      target && !highlightedPlace
        ? `Место из уведомления не найдено на карте. ${warning}`.trim()
        : warning,
    retry: () => void mapQuery.refetch(),
    updatedAt: map?.serverTime ?? 0,
    places,
    floors,
    floor,
    setFloor: setSelectedFloor,
    role,
    currentUser,
    session,
    bookingDeadline,
    extensionOffered: booking?.extensionOffered ?? false,
    extending: extendMutation.isPending,
    bookingActionPending,
    cancelDisabled,
    cancellation,
    openCancellation: () => {
      if (booking && !cancelDisabled) setDialog({ type: 'cancelOwn', bookingId: booking.id })
    },
    extend,
    dialog,
    setDialog: changeDialog,
    closeDialog: () => changeDialog(null),
    adminPending: admin.pending,
    adminError: admin.error,
    openAdminCancellation:
      selectedPlace && adminBookingId
        ? () =>
            changeDialog({
              type: 'adminCancel',
              placeId: selectedPlace.id,
              bookingId: adminBookingId,
            })
        : undefined,
    cancelAsAdmin,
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
