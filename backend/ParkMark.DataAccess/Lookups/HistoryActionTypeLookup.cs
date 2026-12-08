using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class HistoryActionTypeLookup(HistoryActionType id, string name)
    {
        public HistoryActionType Id { get; } = id;
        public string Name { get; } = name;
    }
}
