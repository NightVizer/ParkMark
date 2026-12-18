import { useState } from 'react'
import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import { TextField } from '@/UI/TextField/TextField'
import { apiErrorMessage } from '@/api/client'
import type { Employee, ParkingPlace } from '@/entities/parking'
import { useEmployeeSearch } from '@/hooks/useEmployeeSearch'
import { AdminActionDialog, type AdminDialogProps } from './AdminActionDialog'
import styles from './dialogs.module.scss'

type Props = AdminDialogProps & {
  place: ParkingPlace
  currentUser: Employee
  employees?: Employee[]
  onConfirm: (reason: string, targetUserId?: string) => void
  canAssignSelf: boolean
}

export function AssignPlaceDialog({
  place,
  currentUser,
  employees,
  onConfirm,
  canAssignSelf,
  ...props
}: Props) {
  const [self, setSelf] = useState(canAssignSelf)
  const [input, setInput] = useState('')
  const [userId, setUserId] = useState('')
  const { query, items, loading } = useEmployeeSearch(input, !self && !employees)
  const options = employees
    ? employees.map(({ id, name }) => ({ id, employeeId: id, fullName: name }))
    : items.filter((item) => item.employeeId !== currentUser.id)
  const selected = options.find((item) => item.id === userId)
  const searching = !employees && loading
  const label = self ? 'Занять место' : 'Назначить место'

  return (
    <AdminActionDialog
      {...props}
      title={`${label} №${place.number}`}
      confirmLabel={label}
      disabled={self ? !canAssignSelf : !selected}
      onConfirm={(reason) => {
        if (self && canAssignSelf) onConfirm(reason)
        else if (!self && selected) onConfirm(reason, selected.id)
      }}
    >
      <div className={styles.switch} role="group" aria-label="Кому назначить место">
        <Button
          aria-pressed={self}
          disabled={props.pending}
          variant={self ? 'primary' : 'secondary'}
          onClick={() => setSelf(true)}
        >
          Для себя
        </Button>
        <Button
          aria-pressed={!self}
          disabled={props.pending}
          variant={self ? 'secondary' : 'primary'}
          onClick={() => setSelf(false)}
        >
          Для сотрудника
        </Button>
      </div>
      {self ? (
        <>
          <p>
            {currentUser.name}
            <br />
            ID {currentUser.id}
          </p>
          {!canAssignSelf && (
            <p className={styles.muted}>
              {place.availableForMe === false
                ? 'Это место вам недоступно.'
                : 'Сначала освободите своё текущее место.'}
            </p>
          )}
        </>
      ) : (
        <>
          {!employees && (
            <TextField
              label="Поиск сотрудника"
              type="search"
              autoComplete="off"
              placeholder="ФИО или ID"
              disabled={props.pending}
              value={input}
              onChange={(event) => {
                setUserId('')
                setInput(event.target.value)
              }}
            />
          )}
          <Select
            label={selected ? `Сотрудник · ID ${selected.employeeId}` : 'Сотрудник'}
            className={styles.staffSelect}
            value={selected?.id ?? ''}
            disabled={props.pending || !options.length}
            onChange={(event) => setUserId(event.target.value)}
          >
            <option value="" disabled>
              {searching ? 'Ищем сотрудников…' : 'Выберите сотрудника'}
            </option>
            {options.map((employee) => (
              <option key={employee.id} value={employee.id}>
                {employee.fullName}
                {employee.id !== selected?.id && ` · ID ${employee.employeeId}`}
              </option>
            ))}
          </Select>
          {!employees && !searching && query.isError ? (
            <>
              <p className={styles.error} role="alert">
                {apiErrorMessage(query.error)}
              </p>
              <Button
                variant="secondary"
                disabled={props.pending}
                onClick={() =>
                  void (query.isFetchNextPageError ? query.fetchNextPage() : query.refetch())
                }
              >
                Повторить поиск
              </Button>
            </>
          ) : !employees && !searching && query.hasNextPage ? (
            <Button
              variant="secondary"
              disabled={props.pending || query.isFetchingNextPage}
              onClick={() => void query.fetchNextPage()}
            >
              {query.isFetchingNextPage ? 'Загружаем…' : 'Показать ещё'}
            </Button>
          ) : (
            !searching &&
            !options.length && (
              <p className={styles.muted} role="status">
                Сотрудники не найдены.
              </p>
            )
          )}
        </>
      )}
      {!employees && (
        <p className={styles.muted}>
          {self
            ? 'Если у вас есть активная бронь, она будет отменена.'
            : 'Если у сотрудника есть активная бронь, она будет отменена.'}
        </p>
      )}
    </AdminActionDialog>
  )
}
