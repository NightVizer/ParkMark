using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class OccupancySourceLookup(OccupancySource id, string name)
    {
        public OccupancySource Id { get; } = id;
        public string Name { get; } = name;
    }
}
