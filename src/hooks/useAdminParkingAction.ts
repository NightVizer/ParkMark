import { useMutation, useQueryClient } from '@tanstack/react-query'
import { ApiError, apiErrorMessage } from '@/api/client'
import { parkingMapKey, releaseAllSpots, updateSpotAsAdmin } from '@/api/parking'
import type { AdminParkingAction } from '@/entities/parking'

type Command =
  | { type: 'releaseAll'; reason: string }
  | { type: 'spot'; spotId: string; action: AdminParkingAction; reason: string }

async function performAction(command: Command) {
  if (command.type === 'releaseAll') {
    const count = await releaseAllSpots(command.reason)
    return `Освобождено мест: ${count}`
  }
  const { action, spotId, reason } = command
  const { ownerNotified } = await updateSpotAsAdmin(spotId, action, reason)
  switch (action.type) {
    case 'assign':
      return action.targetUserId ? 'Место назначено сотруднику' : 'Место занято'
    case 'release':
      return ownerNotified
        ? 'Владельцу отправлен запрос на освобождение места'
        : 'Место освобождено'
    case 'close':
      return 'Место закрыто'
    case 'reopen':
      return 'Место снова открыто'
  }
}

function errorMessage(error: unknown) {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'user_not_found':
        return 'Сотрудник не найден. Выберите другого сотрудника.'
      case 'spot_not_allowed':
        return 'Это место недоступно выбранному сотруднику.'
      case 'validation_failed':
        return 'Проверьте причину и данные операции.'
    }
  }
  return apiErrorMessage(error)
}

export function useAdminParkingAction(onFinish: (message: string) => void) {
  const queryClient = useQueryClient()
  const mutation = useMutation({
    mutationFn: performAction,
    onSuccess: async (message) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: parkingMapKey }),
        queryClient.invalidateQueries({ queryKey: ['history'] }),
      ])
      onFinish(message)
    },
    onError: async (error, command) => {
      if (
        error instanceof ApiError &&
        (error.code === 'spot_not_found' || error.code === 'transition_not_allowed')
      ) {
        await queryClient.invalidateQueries({ queryKey: parkingMapKey })
        onFinish(
          error.code === 'spot_not_found'
            ? 'Место не найдено. Проверьте карту.'
            : command.type === 'spot' && command.action.type === 'assign'
              ? 'Назначение невозможно. Проверьте, свободно ли место и нет ли у сотрудника другого места.'
              : 'Состояние места изменилось. Выберите место ещё раз.',
        )
      }
    },
  })
  return {
    submit: mutation.mutate,
    pending: mutation.isPending,
    error: mutation.isError ? errorMessage(mutation.error) : '',
    reset: mutation.reset,
  }
}
