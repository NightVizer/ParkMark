using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class NotificationTypeLookup(NotificationType id, string name)
    {
        public NotificationType Id { get; } = id;
        public string Name { get; } = name;
    }
}
