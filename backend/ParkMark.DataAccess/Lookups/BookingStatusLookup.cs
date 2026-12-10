using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class BookingStatusLookup(BookingStatus id, string name)
    {
        public BookingStatus Id { get; } = id;
        public string Name { get; } = name;
    }
}
