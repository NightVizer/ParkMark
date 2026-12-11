import { useState } from 'react'
import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import type { Employee, ParkingPlace } from '@/entities/parking'
import styles from './dialogs.module.scss'

type Props = {
  place: ParkingPlace
  currentUser: Employee
  employees: Employee[]
  onClose: () => void
  onConfirm: (employee: Employee) => void
  canAssignSelf: boolean
}
export function AssignPlaceDialog({
  place,
  currentUser,
  employees,
  onClose,
  onConfirm,
  canAssignSelf,
}: Props) {
  const [target, setTarget] = useState<'self' | 'employee'>('self')
  const [employeeId, setEmployeeId] = useState('')
  const selected =
    target === 'self' ? currentUser : employees.find((employee) => employee.id === employeeId)
  return (
    <Modal
      title={`${target === 'self' ? 'Занять' : 'Назначить'} место №${place.number}`}
      onClose={onClose}
    >
      <form
        className={styles.form}
        onSubmit={(event) => {
          event.preventDefault()
          if (selected && (target !== 'self' || canAssignSelf)) onConfirm(selected)
        }}
      >
        <div className={styles.switch} role="group" aria-label="Кому назначить место">
          <Button
            aria-pressed={target === 'self'}
            variant={target === 'self' ? 'primary' : 'secondary'}
            onClick={() => setTarget('self')}
          >
            Для себя
          </Button>
          <Button
            aria-pressed={target === 'employee'}
            variant={target === 'employee' ? 'primary' : 'secondary'}
            onClick={() => setTarget('employee')}
          >
            Для сотрудника
          </Button>
        </div>
        {target === 'self' ? (
          <p>
            {currentUser.name}
            <br />
            ID {currentUser.id}
          </p>
        ) : (
          <Select
            label="Сотрудник"
            value={employeeId}
            onChange={(event) => setEmployeeId(event.target.value)}
          >
            <option value="" disabled>
              Выберите сотрудника
            </option>
            {employees.map((employee) => (
              <option key={employee.id} value={employee.id}>
                {employee.name} · ID {employee.id}
              </option>
            ))}
          </Select>
        )}
        {target === 'self' && !canAssignSelf && (
          <p className={styles.muted}>Сначала освободите своё текущее место.</p>
        )}
        <Button type="submit" disabled={!selected || (target === 'self' && !canAssignSelf)}>
          {target === 'self' ? 'Занять место' : 'Назначить место'}
        </Button>
        <Button variant="secondary" onClick={onClose}>
          Отмена
        </Button>
      </form>
    </Modal>
  )
}
