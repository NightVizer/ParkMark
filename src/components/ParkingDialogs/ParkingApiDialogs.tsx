import type { ParkingApiController } from '@/hooks/useParkingApi'
import { isManaged } from '@/entities/parking'
import { AdminReleaseDialog } from './AdminReleaseDialog'
import { AssignPlaceDialog } from './AssignPlaceDialog'
import { ClosePlaceDialog } from './ClosePlaceDialog'
import { CancelBookingDialog } from './CancelBookingDialog'
import { ManualParkingDialog } from './ManualParkingDialog'
import { PlaceInfoDialog } from './PlaceInfoDialog'
import { ParkingConflictDialog } from './ParkingConflictDialog'
import { ReleaseAllDialog } from './ReleaseAllDialog'
import { ReleasePlaceDialog } from './ReleasePlaceDialog'
import { RestrictedPlaceDialog } from './RestrictedPlaceDialog'
import { Button } from '@/UI/Button/Button'
import { Modal } from '@/UI/Modal/Modal'

export function ParkingApiDialogs({ parking }: { parking: ParkingApiController }) {
  const { dialog, selectedPlace, closeDialog } = parking
  if (parking.arrivalResult) {
    const dismiss = () => void parking.dismissArrival()
    return (
      <Modal
        title={
          parking.arrivalResult.status === 'changed' ? 'Место изменилось' : 'Приезд не подтверждён'
        }
        onClose={dismiss}
        compact
      >
        <p>{parking.arrivalResult.message}</p>
        <Button onClick={dismiss}>Понятно</Button>
      </Modal>
    )
  }
  if (!dialog) return null
  const adminPlace =
    !parking.onlineOnlyDisabled &&
    parking.role === 'admin' &&
    selectedPlace &&
    isManaged(selectedPlace)
      ? selectedPlace
      : null
  const adminProps = {
    onClose: closeDialog,
    pending: parking.adminPending,
    error: parking.adminError,
  }

  const { type } = dialog
  switch (type) {
    case 'info':
      return selectedPlace ? (
        <PlaceInfoDialog
          place={selectedPlace}
          role={parking.role}
          hasBooking={parking.session.state === 'booked'}
          onClose={closeDialog}
          onCancel={parking.openAdminCancellation}
          onAssign={
            adminPlace
              ? () => parking.setDialog({ type: 'assign', placeId: adminPlace.id })
              : undefined
          }
          onClosePlace={
            adminPlace
              ? () => parking.setDialog({ type: 'close', placeId: adminPlace.id })
              : undefined
          }
          onReopen={
            adminPlace
              ? () => parking.setDialog({ type: 'reopen', placeId: adminPlace.id })
              : undefined
          }
          onRelease={
            adminPlace
              ? () =>
                  parking.setDialog({
                    type: adminPlace.id === parking.ownPlace?.id ? 'release' : 'adminRelease',
                    placeId: adminPlace.id,
                  })
              : undefined
          }
          onOccupyWithoutBooking={
            parking.canOccupyManually
              ? () => parking.setDialog({ type: 'manual', placeId: selectedPlace.id })
              : undefined
          }
        />
      ) : null
    case 'assign':
      return adminPlace ? (
        <AssignPlaceDialog
          {...adminProps}
          place={adminPlace}
          currentUser={parking.currentUser}
          canAssignSelf={parking.session.state !== 'parked' && adminPlace.availableForMe}
          onConfirm={(reason, targetUserId) =>
            parking.changeSpot({ type: 'assign', targetUserId }, reason)
          }
        />
      ) : null
    case 'close':
    case 'reopen':
      return adminPlace ? (
        <ClosePlaceDialog
          {...adminProps}
          place={adminPlace}
          reopen={type === 'reopen'}
          onConfirm={(reason) => parking.changeSpot({ type }, reason)}
        />
      ) : null
    case 'adminRelease':
      return adminPlace ? (
        <AdminReleaseDialog
          {...adminProps}
          place={adminPlace}
          onConfirm={(reason, doNotAskOwner) =>
            parking.changeSpot({ type: 'release', doNotAskOwner }, reason)
          }
        />
      ) : null
    case 'adminCancel':
      return adminPlace && adminPlace.heldBookingId === dialog.bookingId ? (
        <CancelBookingDialog {...adminProps} place={adminPlace} onConfirm={parking.cancelAsAdmin} />
      ) : null
    case 'cancelOwn':
      return (
        <CancelBookingDialog
          onClose={closeDialog}
          onConfirm={parking.cancelOwn}
          offline={parking.offline}
          disabled={parking.cancelDisabled}
        />
      )
    case 'releaseAll':
      return parking.role === 'admin' ? (
        <ReleaseAllDialog {...adminProps} onConfirm={parking.releaseAll} />
      ) : null
    case 'release':
      return parking.ownPlace && parking.ownPlace.id === dialog.placeId ? (
        <ReleasePlaceDialog
          place={parking.ownPlace}
          onClose={closeDialog}
          onConfirm={parking.release}
        />
      ) : null
    case 'manual':
      return selectedPlace ? (
        <ManualParkingDialog
          place={selectedPlace}
          hasBooking={parking.session.state === 'booked'}
          onClose={closeDialog}
          onConfirm={parking.occupy}
        />
      ) : null
    case 'restricted':
      return selectedPlace ? (
        <RestrictedPlaceDialog number={selectedPlace.number} onClose={closeDialog} />
      ) : null
    case 'conflict':
    case 'manualConflict':
      return selectedPlace ? (
        <ParkingConflictDialog
          number={selectedPlace.number}
          manual={dialog.type === 'manualConflict'}
          onClose={closeDialog}
        />
      ) : null
  }
}
