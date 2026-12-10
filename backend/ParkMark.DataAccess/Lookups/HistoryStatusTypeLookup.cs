using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class HistoryStatusTypeLookup(HistoryStatus id, string name)
    {
        public HistoryStatus Id { get; } = id;
        public string Name { get; } = name;
    }
}
