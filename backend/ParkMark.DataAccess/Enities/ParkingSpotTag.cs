using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Enities
{
    internal class ParkingSpotTag
    {
        public Guid SpotId { get; init; }
        public SpotTag SpotTagId { get; init; }
    }
}
