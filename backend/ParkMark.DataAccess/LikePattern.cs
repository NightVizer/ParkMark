namespace ParkMark.DataAccess;

/// <summary>Шаблоны ILIKE для поиска подстроки: спецсимволы LIKE в слове поиска экранируются.</summary>
internal static class LikePattern
{
    /// <summary>Символ экранирования, который передаётся в ILIKE.</summary>
    public const string Escape = "\\";

    /// <summary>Шаблон «содержит слово»: <c>%слово%</c> с экранированными <c>%</c>, <c>_</c> и символом экранирования.</summary>
    public static string Containing(string word) =>
        "%" + word.Replace(Escape, Escape + Escape, StringComparison.Ordinal)
            .Replace("%", Escape + "%", StringComparison.Ordinal)
            .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";

    /// <summary>Слова строки поиска, разделённые пробелами.</summary>
    public static string[] Words(string search) =>
        search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
