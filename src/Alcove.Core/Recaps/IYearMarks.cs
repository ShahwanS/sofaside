namespace Alcove.Core.Recaps;

/// <summary>Each game's hours at the start of a year, so that a later look back can tell the years apart.</summary>
public interface IYearMarks
{
    /// <returns>Null when nothing was written down for that year.</returns>
    IReadOnlyDictionary<Guid, TimeSpan>? Load(int year);

    void Save(int year, IReadOnlyDictionary<Guid, TimeSpan> hours);
}
