using System.Text;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Infrastructure.Tests;

public sealed class SignInKeysTests : IDisposable
{
    private static readonly StoreSession Session =
        new("42", "Sam", "secret-access", "secret-refresh", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

    private readonly TemporaryFolder _folder = new();
    private readonly SignInKeys _keys;

    public SignInKeysTests() => _keys = new SignInKeys(_folder.Path, new LogFile(_folder.File("test.log")));

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Remembers_a_session_without_writing_it_down_readably()
    {
        _keys.Save(StoreId.Gog, Session);

        var file = Encoding.UTF8.GetString(File.ReadAllBytes(_folder.File("gog.key")));
        Assert.Equal(Session, _keys.Load(StoreId.Gog));
        Assert.DoesNotContain("secret", file, StringComparison.Ordinal);
        Assert.Null(_keys.Load(StoreId.Epic));
    }

    [Fact]
    public void A_damaged_file_counts_as_signed_out()
    {
        File.WriteAllText(_folder.File("gog.key"), "nonsense");

        Assert.Null(_keys.Load(StoreId.Gog));
    }

    [Fact]
    public void Forgets_a_session()
    {
        _keys.Save(StoreId.Gog, Session);
        _keys.Delete(StoreId.Gog);

        Assert.Null(_keys.Load(StoreId.Gog));
        Assert.Empty(Directory.GetFiles(_folder.Path, "*.key*"));
    }

    [Fact]
    public void A_session_never_shows_its_tokens_as_text() =>
        Assert.DoesNotContain("secret", $"{Session}", StringComparison.Ordinal);
}
