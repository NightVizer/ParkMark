export type HistoryEvent = {
  id: string
  time: string
  day: 'today' | 'yesterday'
  floor: number
  place: number
  title: string
  fromStatus: string
  toStatus: string
  employee: string
  employeeId: string
  subject: string
  subjectId: string
  reason: string
  detailReason: string
  date: string
  initiator: string
}

export const historyEvents: HistoryEvent[] = [
  {
    id: 'place-released',
    time: '09:35',
    day: 'today',
    floor: 1,
    place: 2,
    title: 'Место освобождено',
    fromStatus: 'Занято',
    toStatus: 'Свободно',
    employee: 'Смирнов А. В.',
    employeeId: '1001',
    subject: 'Коколов Илья Павлович',
    subjectId: '1004',
    reason: 'сотрудник уехал',
    detailReason: 'сотрудник уехал и не освободил место в приложении',
    date: '28 октября 2026 · 09:35',
    initiator: 'Смирнов Алексей Викторович',
  },
  {
    id: 'place-temporarily-closed',
    time: '09:30',
    day: 'today',
    floor: 1,
    place: 5,
    title: 'Место временно закрыто',
    fromStatus: 'Занято',
    toStatus: 'Временно недоступно',
    employee: 'Смирнов А. В.',
    employeeId: '1001',
    subject: 'Смирнов Алексей Викторович',
    subjectId: '1001',
    reason: 'технические работы',
    detailReason: 'технические работы',
    date: '28 октября 2026 · 09:30',
    initiator: 'Смирнов Алексей Викторович',
  },
  {
    id: 'place-occupied-manually',
    time: '09:20',
    day: 'today',
    floor: 2,
    place: 13,
    title: 'Место занято вручную',
    fromStatus: 'Свободно',
    toStatus: 'Занято',
    employee: 'Иванова М. С.',
    employeeId: '1002',
    subject: 'Иванова Мария Сергеевна',
    subjectId: '1002',
    reason: 'изменение внесено вручную',
    detailReason: 'изменение внесено вручную',
    date: '28 октября 2026 · 09:20',
    initiator: 'Иванова Мария Сергеевна',
  },
]
