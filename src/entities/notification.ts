export type Notification = {
  id: string
  title: string
  body: string
  createdAt: string
  unread: boolean
  reason?: string | null
  spot?: { spotId?: string; number: string; floorNumber: string } | null
}

export type NotificationPage = {
  items: Notification[]
  nextCursor: string | null
}

const dateFormat = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'short', timeStyle: 'short' })

export function formatNotificationDate(value: string) {
  return dateFormat.format(new Date(value))
}
