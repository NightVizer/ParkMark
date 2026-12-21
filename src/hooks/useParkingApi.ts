import { useEffect, useMemo, useRef, useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  arriveAtParking,
  createBooking,
  extendBooking,
  parkingMapKey,
  type ParkingMap,
} from '@/api/parking'
import { ApiError, apiErrorMessage } from '@/api/client'
import { isOffline } from '@/api/network'
import { getSessionId } from '@/api/session'
import { getNotifications } from '@/api/notifications'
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
import { cacheParking, db } from '@/storage/database'
import { queueArrival, recordAction, requestCancellation } from '@/storage/pendingActions'

function noSpotsMessage(cancelled: boolean, address?: string) {
  const message = cancelled ? 'Мест нет. Бронь отменена.' : 'Мест нет.'
  const alternative =
    !address || address === 'Адрес запасной парковки не задан'
      ? 'Адрес запасной парковки не задан.'
      : 'Запасная парковка — ' + address
  return message + ' ' + alternative
}

export function useParkingApi(
  profile: Profile | Pick<Profile, 'id'>,
  isAdmin: boolean,
  notificationSpot?: Notification['spot'],
) {
  const queryClient = useQueryClient()
  const { mapQuery, warning } = useParkingRealtime(profile.id, isAdmin)
  const { offline, local, count } = useOfflineParking()
  const arrival = local?.arrival
  const pendingArrival = arrival?.status === 'pending' ? arrival.spot : undefined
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
  const [focusedSpot, setFocusedSpot] = useState(notificationSpot)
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
  const arrivalTarget = arrival?.status === 'changed' ? arrival.spot : pendingArrival
  const target = selectedFloor === null ? (arrivalTarget ?? focusedSpot) : null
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
    floors.find((value) => String(value) === String(selectedFloor ?? target?.floorNumber)) ??
    places.find((place) => place.id === map?.my.occupiedSpot?.spotId)?.floor ??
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
  const confirmedBooking = mapQuery.data?.my.booking
  const confirmedOccupancy = mapQuery.data?.my.occupiedSpot
  const previousBooking = useRef<ParkingMap['my']['booking']>(null)
  useEffect(() => {
    if (offline || confirmedBooking === undefined) return
    const previous = previousBooking.current
    previousBooking.current = confirmedBooking
    if (!previous || confirmedBooking || confirmedOccupancy) return

    const controller = new AbortController()
    void getNotifications(null, controller.signal)
      .then(({ items }) => {
        const ended = items.find(
          (item) => item.type === 'BookingEnded' && item.bookingId === previous.id,
        )
        if (controller.signal.aborted || ended?.reason !== 'Мест нет') return
        const message = previous.alternativeAddress
          ? noSpotsMessage(true, previous.alternativeAddress)
          : ended.body
        setNotice({ message })
      })
      .catch(() => undefined)
    return () => controller.abort()
  }, [confirmedBooking, confirmedOccupancy, offline])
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
    !pendingArrival &&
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

  function handleBookingError(error: unknown, action: 'reserve' | 'arrive') {
    if (
      action === 'arrive' &&
      error instanceof ApiError &&
      (error.code === 'booking_not_active' || error.code === 'booking_not_found')
    ) {
      setNotice((current) => current ?? { message: 'Бронь больше не действует.' })
      return invalidateMap()
    }
    if (!(error instanceof ApiError) || error.code !== 'no_spots') return handleError(error)

    setDialog(null)
    if (action === 'arrive') previousBooking.current = null
    showNotice(noSpotsMessage(action === 'arrive', error.alternativeAddress))
    return invalidateMap()
  }

  const bookingMutation = useMutation({
    mutationFn: createBooking,
    onSuccess: async (created) => {
      setDialog(null)
      const current = queryClient.getQueryData<ParkingMap>(parkingMapKey)
      if (current && !current.my.booking && !current.my.occupiedSpot) {
        const updated = { ...current, my: { ...current.my, booking: created } }
        await cacheParking(profile.id, updated, getSessionId(), isAdmin).catch(() => undefined)
        queryClient.setQueryData<ParkingMap>(parkingMapKey, (value) =>
          value === current ? updated : value,
        )
      }
      showNotice('Место забронировано')
      await invalidateMap()
    },
    onError: (error) => handleBookingError(error, 'reserve'),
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
    mutationFn: async (bookingId: string) => {
      if (!offline) {
        try {
          return await arriveAtParking(bookingId)
        } catch (error) {
          if (error instanceof ApiError || !isOffline() || !booking?.heldSpot) throw error
        }
      }
      await queueArrival(profile.id, bookingId)
      return null
    },
    onSuccess: async (spot) => {
      setDialog(null)
      setFocusedSpot(spot)
      setSelectedFloor(null)
      if (!spot) return
      showNotice('Прибытие подтверждено')
      await invalidateMap()
    },
    onError: (error) => {
      if (isOffline() && !(error instanceof ApiError)) {
        showNotice('Не удалось сохранить приезд. Проверьте бронь после подключения.')
        return
      }
      return handleBookingError(error, 'arrive')
    },
  })
  const cancelMutation = useMutation({
    mutationFn: (bookingId: string) => requestCancellation(profile.id, bookingId),
    onSuccess: async (result) => {
      setDialog(null)
      previousBooking.current = null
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
  const canArriveOffline =
    !!booking?.heldSpot &&
    bookingDeadline !== null &&
    !!local &&
    !local.storageError &&
    !count &&
    !bookingBusy &&
    !occupancyMutation.isPending
  const arrivalDisabled = offline ? !canArriveOffline : bookingActionPending
  const cancelDisabled =
    bookingBusy ||
    !booking ||
    !local ||
    count > 0 ||
    (offline ? local.storageError : onlineOnlyDisabled)

  function canConfirmBooking(disabled: boolean) {
    if (disabled) return false
    if (bookingDeadline !== null && Date.now() >= bookingDeadline) {
      void invalidateMap()
      return false
    }
    return true
  }

  function extend() {
    if (!booking?.extensionOffered || !canConfirmBooking(bookingActionPending)) return
    setNotice(null)
    extendMutation.mutate(booking.id)
  }

  function arrive() {
    if (!booking) {
      showNotice('Текущая бронь не найдена. Обновите карту.')
      return
    }
    if (!canConfirmBooking(arrivalDisabled)) return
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
        ? `Место №${target.number} не найдено на карте. ${warning}`.trim()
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
    arrivalDisabled,
    pendingArrival,
    arrivalResult: arrival && arrival.status !== 'pending' ? arrival : undefined,
    dismissArrival: async () => {
      if (!arrival || arrival.status === 'pending') return
      if (arrival.status === 'changed') {
        setFocusedSpot(arrival.spot)
        setSelectedFloor(null)
      }
      await db.bookingArrivals.delete(profile.id)
    },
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
