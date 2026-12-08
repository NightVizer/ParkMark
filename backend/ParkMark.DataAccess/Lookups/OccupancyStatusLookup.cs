using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class OccupancyStatusLookup(OccupancyStatus id, string name)
    {
        public OccupancyStatus Id { get; } = id;
        public string Name { get; } = name;
    }
}
