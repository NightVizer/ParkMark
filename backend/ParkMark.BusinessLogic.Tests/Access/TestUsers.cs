using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Tests.Access;

/// <summary>Создаёт пользователей для тестов публичным конструктором модели.</summary>
internal static class TestUsers
{
    /// <summary>Создаёт пользователя с указанной ролью и метками.</summary>
    public static User Create(UserRole role = UserRole.Employee, params UserTag[] tags)
    {
        return new User("100001", "password1", "Иван", "Иванов", role, tags);
    }
}
