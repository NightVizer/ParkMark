using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class SchedulerJobTypeLookup(SchedulerJobType id, string name)
    {
        public SchedulerJobType Id { get; } = id;
        public string Name { get; } = name;
    }
}
