import { Button } from '@/UI/Button/Button'
import { useBookingCountdown } from '@/hooks/useBookingCountdown'
import type { ParkingApiController } from '@/hooks/useParkingApi'
import styles from './ParkingActions.module.scss'

function formatCountdown(seconds: number) {
  const minutes = Math.floor(seconds / 60)
  return `${String(minutes).padStart(2, '0')}:${String(seconds % 60).padStart(2, '0')}`
}

export function BookingActions({ parking }: { parking: ParkingApiController }) {
  const seconds = useBookingCountdown(parking.bookingDeadline)
  const expired = seconds === 0
  const canExtend = parking.extensionOffered && !expired
  const pending = parking.bookingActionPending

  if (parking.cancellation === 'pending')
    return (
      <>
        <h2 role="status">
          {parking.offline ? 'Отмена ожидает отправки' : 'Ожидаем подтверждения отмены'}
        </h2>
        <p>
          {parking.offline
            ? 'Отправим запрос, когда появится связь. До этого бронь может оставаться активной.'
            : 'Обновим карту после ответа сервера.'}
        </p>
      </>
    )

  return (
    <>
      <h2>{canExtend ? 'Продлить бронь?' : 'Место забронировано'}</h2>
      {parking.cancellation === 'rejected' && (
        <p role="alert">Сервер отклонил отмену брони. Попробуйте ещё раз.</p>
      )}
      <p>
        {expired
          ? parking.offline
            ? 'Время истекло. Подключитесь к интернету, чтобы проверить бронь.'
            : 'Время истекло. Проверяем статус брони…'
          : parking.offline
            ? parking.arrivalDisabled
              ? 'Чтобы подтвердить приезд и узнать номер места, подключитесь к интернету.'
              : 'Нажмите «Я приехал», чтобы увидеть место по последним сохранённым данным.'
            : 'Номер места появится после нажатия «Я приехал».'}
      </p>
      {seconds !== null && (
        <div className={styles.countdown} data-offer={parking.extensionOffered}>
          <span>{parking.extensionOffered ? 'До отмены брони' : 'До окончания брони'}</span>
          <strong role="timer">{formatCountdown(seconds)}</strong>
        </div>
      )}
      {canExtend && (
        <Button onClick={parking.extend} disabled={pending}>
          {parking.extending ? 'Продлеваем…' : 'Продлить бронь'}
        </Button>
      )}
      <div className={styles.row}>
        <Button
          variant={canExtend ? 'secondary' : 'primary'}
          onClick={parking.arrive}
          disabled={parking.arrivalDisabled || expired}
        >
          Я приехал
        </Button>
        <Button
          variant="secondary"
          onClick={parking.openCancellation}
          disabled={parking.cancelDisabled}
        >
          Отменить бронь
        </Button>
      </div>
    </>
  )
}
