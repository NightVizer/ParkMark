using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;

namespace ParkMark.DataAccess.Lookups
{
    internal class UserRoleLookup(UserRole id, string name)
    {
        public UserRole Id { get; } = id;
        public string Name { get; } = name;
    }
}
