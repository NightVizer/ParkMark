namespace ParkMark.DataAccess;

public sealed record RepositoryPage<T>(IReadOnlyList<T> Items, string? NextCursor);
