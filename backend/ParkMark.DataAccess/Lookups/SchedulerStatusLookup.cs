using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class SchedulerStatusLookup(SchedulerStatus id, string name)
    {
        public SchedulerStatus Id { get; } = id;
        public string Name { get; } = name;
    }
}
