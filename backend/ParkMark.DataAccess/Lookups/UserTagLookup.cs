using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Lookups
{
    internal class UserTagLookup(UserTag id, string name)
    {
        public UserTag Id { get; } = id;
        public string Name { get; } = name;
    }
}
