namespace Alcove.Core.Games;

/// <summary>Names a store. A value rather than an enum, so a new store needs no change here.</summary>
public readonly record struct StoreId(string Value)
{
    public static readonly StoreId Steam = new("steam");
    public static readonly StoreId Epic = new("epic");
    public static readonly StoreId Gog = new("gog");
    public static readonly StoreId Ubisoft = new("ubisoft");
    public static readonly StoreId BattleNet = new("battlenet");

    /// <summary>Games the user added by hand.</summary>
    public static readonly StoreId Manual = new("manual");

    public override string ToString() => Value;
}
