using Sofaside.Core.Discovery;
using Sofaside.Infrastructure.Metadata;

namespace Sofaside.Infrastructure.Tests;

public sealed class SteamWishlistTests
{
    [Fact]
    public void Follows_the_users_order_and_puts_unranked_games_last_newest_first()
    {
        var ids = SteamWishlist.ParseIds("""
            { "response": { "items": [
                { "appid": 1, "priority": 0, "date_added": 10 }, { "appid": 2, "priority": 2, "date_added": 10 },
                { "appid": 3, "priority": 0, "date_added": 20 }, { "appid": 4, "priority": 1, "date_added": 10 }
            ] } }
            """);
        Assert.Equal([4, 2, 3, 1], ids);
    }

    [Fact]
    public void An_empty_or_private_wishlist_has_no_games() =>
        Assert.Empty(SteamWishlist.ParseIds("""{ "response": {} }"""));

    [Fact]
    public void Reads_price_and_cover_and_skips_games_steam_no_longer_shows()
    {
        var wishes = SteamWishlist.ParseItems("""
            { "response": { "store_items": [
                { "appid": 7, "visible": true, "name": "Biped",
                  "best_purchase_option": { "formatted_final_price": "1,24€", "discount_pct": 90 },
                  "assets": { "asset_url_format": "steam/apps/7/${FILENAME}?t=5", "library_capsule": "a/c.jpg" } },
                { "appid": 8, "visible": true, "name": "Not out yet" },
                { "id": 9, "appid": 0, "success": 15, "visible": false, "name": "" }
            ] } }
            """);

        const string cover = "https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/7/a/c.jpg?t=5";
        Assert.Equal(
            [new Wish("7", "Biped", cover, "1,24€", 90), new Wish("8", "Not out yet", null, null, 0)],
            wishes);
    }
}
