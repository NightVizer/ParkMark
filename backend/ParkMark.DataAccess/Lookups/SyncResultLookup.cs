using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class SyncResultLookup(SyncResult id, string name)
    {
        public SyncResult Id { get; } = id;
        public string Name { get; } = name;
    }
}
