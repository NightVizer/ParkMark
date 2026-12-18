import { employees } from '@/entities/parkingMocks'
import type { ParkingController } from '@/hooks/useParkingDemo'
import { PlaceInfoDialog } from './PlaceInfoDialog'
import { AssignPlaceDialog } from './AssignPlaceDialog'
import { ReleasePlaceDialog } from './ReleasePlaceDialog'
import { CancelBookingDialog } from './CancelBookingDialog'
import { ClosePlaceDialog } from './ClosePlaceDialog'
import { ManualParkingDialog } from './ManualParkingDialog'
import { ParkingConflictDialog } from './ParkingConflictDialog'
import { RestrictedPlaceDialog } from './RestrictedPlaceDialog'
import { ReleaseAllDialog } from './ReleaseAllDialog'

export function ParkingDialogs({ parking }: { parking: ParkingController }) {
  const { dialog, selectedPlace: place, closeDialog: onClose } = parking
  if (!dialog) return null
  if (dialog.type === 'cancelOwn')
    return <CancelBookingDialog onClose={onClose} onConfirm={parking.cancelOwn} />
  if (dialog.type === 'releaseAll')
    return parking.role === 'admin' ? (
      <ReleaseAllDialog onClose={onClose} onConfirm={parking.releaseAll} />
    ) : null
  if (!place) return null
  switch (dialog.type) {
    case 'info':
      return (
        <PlaceInfoDialog
          place={place}
          role={parking.role}
          onClose={onClose}
          onOccupyWithoutBooking={
            parking.canOccupyManually
              ? () => parking.setDialog({ type: 'manual', placeId: place.id })
              : undefined
          }
          onAssign={() => parking.setDialog({ type: 'assign', placeId: place.id })}
          onRelease={() => parking.setDialog({ type: 'release', placeId: place.id })}
          onCancel={() => parking.setDialog({ type: 'cancel', placeId: place.id })}
          onClosePlace={() => parking.setDialog({ type: 'close', placeId: place.id })}
          onReopen={() => parking.setDialog({ type: 'reopen', placeId: place.id })}
        />
      )
    case 'assign':
      return (
        <AssignPlaceDialog
          place={place}
          currentUser={parking.currentUser}
          employees={employees}
          canAssignSelf={parking.session.state !== 'parked'}
          onClose={onClose}
          onConfirm={(_, id) => {
            const employee = id ? employees.find((item) => item.id === id) : parking.currentUser
            if (employee) parking.occupy(employee)
          }}
        />
      )
    case 'release':
      return <ReleasePlaceDialog place={place} onClose={onClose} onConfirm={parking.release} />
    case 'cancel':
      return <CancelBookingDialog place={place} onClose={onClose} onConfirm={parking.release} />
    case 'close':
    case 'reopen':
      return (
        <ClosePlaceDialog
          place={place}
          reopen={dialog.type === 'reopen'}
          onClose={onClose}
          onConfirm={parking.changeAvailability}
        />
      )
    case 'manual':
      return (
        <ManualParkingDialog place={place} onClose={onClose} onConfirm={() => parking.occupy()} />
      )
    case 'restricted':
      return <RestrictedPlaceDialog number={place.number} onClose={onClose} />
    case 'conflict':
      return <ParkingConflictDialog number={place.number} onClose={onClose} />
    case 'manualConflict':
      return <ParkingConflictDialog number={place.number} manual onClose={onClose} />
  }
}
