import { useEffect, useRef } from 'react'
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { InfiniteData } from '@tanstack/react-query'
import {
  getNotification,
  getNotifications,
  getUnreadCount,
  markNotificationRead,
} from '@/api/notifications'
import type { Notification, NotificationPage } from '@/entities/notification'
import { useNetworkStatus } from './useNetworkStatus'

const listKey = ['notifications', 'list'] as const
const countKey = ['notifications', 'unread-count'] as const
const detailKey = (id: string) => ['notifications', 'detail', id] as const

export function useNotifications() {
  return useInfiniteQuery({
    queryKey: listKey,
    initialPageParam: null as string | null,
    queryFn: ({ pageParam, signal }) => getNotifications(pageParam, signal),
    getNextPageParam: (page, _, __, cursors) =>
      cursors.includes(page.nextCursor) ? undefined : page.nextCursor,
    staleTime: 0,
  })
}

export function useUnreadCount() {
  const offline = useNetworkStatus()
  return useQuery({
    enabled: !offline,
    queryKey: countKey,
    queryFn: ({ signal }) => getUnreadCount(signal),
    refetchInterval: 60_000,
  })
}

export function useNotification(id: string) {
  const client = useQueryClient()
  const query = useQuery({
    queryKey: detailKey(id),
    queryFn: ({ signal }) => getNotification(id, signal),
  })
  const { mutate, isError, variables } = useMutation({
    mutationFn: markNotificationRead,
    onSuccess: (_, readId) => {
      client.setQueryData<Notification>(
        detailKey(readId),
        (item) => item && { ...item, unread: false },
      )
      client.setQueryData<InfiniteData<NotificationPage>>(
        listKey,
        (data) =>
          data && {
            ...data,
            pages: data.pages.map((page) => ({
              ...page,
              items: page.items.map((item) =>
                item.id === readId ? { ...item, unread: false } : item,
              ),
            })),
          },
      )
      void client.invalidateQueries({ queryKey: countKey })
      void client.invalidateQueries({ queryKey: listKey })
    },
  })

  const attempted = useRef<string | null>(null)
  useEffect(() => {
    if (query.data?.unread && attempted.current !== id) {
      attempted.current = id
      mutate(id)
    }
  }, [id, query.data?.unread, mutate])

  return { query, readFailed: isError && variables === id, retryRead: () => mutate(id) }
}
