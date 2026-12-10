using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class SpotTagLookup(SpotTag id, string code)
    {
        public SpotTag Id { get; } = id;
        public string Code { get; } = code;
    }
}
