using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Enities
{
    internal class AppUserTag
    {
        public Guid UserId { get; init; }
        public UserTag UserTagId { get; init; }
    }
}
