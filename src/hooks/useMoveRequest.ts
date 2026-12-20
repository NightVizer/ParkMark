import { queryOptions, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '@/api/client'
import { isCurrentMoveRequest } from '@/api/notifications'
import { answerMoveRequest, parkingMapKey } from '@/api/parking'
import type { MoveRequestStatus } from '@/entities/notification'

function readAnswer(key: string) {
  try {
    const value = localStorage.getItem(key)
    if (value === 'Accepted' || value === 'Declined' || value === 'Expired') return value
  } catch {
    return null
  }
  return null
}

export function useMoveRequest(notificationId: string, spotId: string) {
  const client = useQueryClient()
  const key = 'parkmark.moveAnswer.' + notificationId
  const options = queryOptions({
    queryKey: ['notifications', 'move-request', notificationId] as const,
    queryFn: async ({ signal }): Promise<MoveRequestStatus> => {
      const saved = readAnswer(key)
      if (saved) return saved
      const current = await isCurrentMoveRequest(notificationId, spotId, signal)
      return current ? 'Pending' : 'Expired'
    },
    staleTime: 0,
  })
  const request = useQuery(options)
  const answer = useMutation({
    mutationFn: async (willMove: boolean): Promise<MoveRequestStatus> => {
      const status = await client.fetchQuery(options)
      if (status !== 'Pending') return status
      try {
        await answerMoveRequest(spotId, willMove)
        return willMove ? 'Accepted' : 'Declined'
      } catch (error) {
        if (
          error instanceof ApiError &&
          ['move_question_not_pending', 'not_your_spot', 'spot_not_found'].includes(error.code)
        )
          return 'Expired'
        throw error
      }
    },
    onSuccess: (status) => {
      client.setQueryData(options.queryKey, status)
      try {
        localStorage.setItem(key, status)
      } catch {
        return
      }
    },
    onSettled: () => {
      void client.invalidateQueries({ queryKey: ['notifications'] })
      void client.invalidateQueries({ queryKey: parkingMapKey })
    },
  })
  return { request, answer }
}
