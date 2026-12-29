namespace Sofaside.Core.Games;

/// <summary>Names a store. A value rather than an enum, so a new store needs no change here.</summary>
public readonly record struct StoreId(string Value)
{
    public static readonly StoreId Steam = new("steam");
    public static readonly StoreId Epic = new("epic");
    public static readonly StoreId Gog = new("gog");
    public static readonly StoreId Ubisoft = new("ubisoft");
    public static readonly StoreId BattleNet = new("battlenet");
    public static readonly StoreId Ea = new("ea");
    public static readonly StoreId Xbox = new("xbox");
    public static readonly StoreId Riot = new("riot");
    public static readonly StoreId Rockstar = new("rockstar");
    public static readonly StoreId Amazon = new("amazon");
    public static readonly StoreId Itch = new("itch");
    public static readonly StoreId Humble = new("humble");

    /// <summary>Games the user added by hand.</summary>
    public static readonly StoreId Manual = new("manual");

    public override string ToString() => Value;
}
