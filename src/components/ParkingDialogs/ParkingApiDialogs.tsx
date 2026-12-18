import type { ParkingApiController } from '@/hooks/useParkingApi'
import { CancelBookingDialog } from './CancelBookingDialog'
import { ManualParkingDialog } from './ManualParkingDialog'
import { PlaceInfoDialog } from './PlaceInfoDialog'
import { ParkingConflictDialog } from './ParkingConflictDialog'
import { ReleaseAllDialog } from './ReleaseAllDialog'
import { ReleasePlaceDialog } from './ReleasePlaceDialog'
import { RestrictedPlaceDialog } from './RestrictedPlaceDialog'

export function ParkingApiDialogs({ parking }: { parking: ParkingApiController }) {
  const { dialog, selectedPlace, closeDialog } = parking
  if (!dialog) return null

  switch (dialog.type) {
    case 'info':
      return selectedPlace ? (
        <PlaceInfoDialog
          place={selectedPlace}
          role={parking.role}
          onClose={closeDialog}
          onOccupyWithoutBooking={
            parking.canOccupyManually
              ? () => parking.setDialog({ type: 'manual', placeId: selectedPlace.id })
              : undefined
          }
        />
      ) : null
    case 'cancelOwn':
      return <CancelBookingDialog onClose={closeDialog} onConfirm={parking.cancelOwn} />
    case 'releaseAll':
      return parking.role === 'admin' ? (
        <ReleaseAllDialog onClose={closeDialog} onConfirm={parking.releaseAll} />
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
