using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class NotificationStatusLookup(NotificationStatus id, string name)
    {
        public NotificationStatus Id { get; } = id;
        public string Name { get; } = name;
    }
}
