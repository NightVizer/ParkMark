import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import type { ParkingController } from '@/hooks/useParkingDemo'
import type { ParkingRole } from '@/entities/parking'
import { statusLabels, placeDescriptions } from '@/entities/parking'
import styles from './ParkingDemoControls.module.scss'

export function ParkingDemoControls({ parking }: { parking: ParkingController }) {
  return (
    <section className={styles.demo} aria-label="Демонстрация интерфейса">
      <h2>Демонстрация интерфейса</h2>
      <p>Локальные данные. Смена роли сбрасывает сценарий.</p>
      <Select
        label="Роль"
        value={parking.role}
        onChange={(event) => parking.changeRole(event.target.value as ParkingRole)}
      >
        <option value="employee">Сотрудник</option>
        <option value="admin">Администратор</option>
      </Select>
      <Select
        label="Информация о месте"
        value=""
        onChange={(event) => parking.setDialog({ type: 'info', placeId: event.target.value })}
      >
        <option value="" disabled>
          Открыть карточку места
        </option>
        {parking.places
          .filter((place) => place.floor === parking.floor)
          .map((place) => (
            <option key={place.id} value={place.id}>
              №{place.number} · {placeDescriptions[place.kind].title} · {statusLabels[place.status]}
            </option>
          ))}
      </Select>
      <Button
        variant="secondary"
        onClick={() => parking.setDialog({ type: 'conflict', placeId: `${parking.floor}-5` })}
      >
        Место уже занято
      </Button>
      <Button
        variant="secondary"
        onClick={() => parking.setDialog({ type: 'restricted', placeId: `${parking.floor}-1` })}
      >
        Место с ограничением
      </Button>
      <Button
        variant="secondary"
        onClick={() => parking.setDialog({ type: 'manualConflict', placeId: `${parking.floor}-3` })}
      >
        Конфликт ручной отметки
      </Button>
      {parking.history.length > 0 && (
        <details>
          <summary>Закрытия мест в этой сессии</summary>
          <ul>
            {parking.history.map((entry, index) => (
              <li key={`${entry.at}-${index}`}>
                {entry.placeId}: {entry.reason}
              </li>
            ))}
          </ul>
        </details>
      )}
    </section>
  )
}
