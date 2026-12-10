using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class HistoryDetailKindLookup(HistoryDetailKind id, string name)
    {
        public HistoryDetailKind Id { get; } = id;
        public string Name { get; } = name;
    }
}
