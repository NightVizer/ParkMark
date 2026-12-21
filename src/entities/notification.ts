export type MoveRequestStatus = 'Pending' | 'Accepted' | 'Declined' | 'Expired'

export type Notification = {
  id: string
  type: string
  title: string
  body: string
  createdAt: string
  unread: boolean
  bookingId?: string
  reason?: string | null
  spot?: { spotId?: string; number: string; floorNumber: string; status?: string } | null
}

export type NotificationPage = {
  items: Notification[]
  nextCursor: string | null
}

const dateFormat = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'short', timeStyle: 'short' })

export function formatNotificationDate(value: string) {
  return dateFormat.format(new Date(value))
}
