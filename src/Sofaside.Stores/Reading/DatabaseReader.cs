namespace Sofaside.Stores.Reading;

/// <summary>Runs a query on another program's database without changing it. Each row is its columns by name.</summary>
public delegate IReadOnlyList<IReadOnlyDictionary<string, string>> DatabaseReader(string path, string query);
