using System.Windows.Media.Imaging;

namespace Sofaside.App.Pictures;

/// <summary>
/// The pictures that were shown last, up to a fixed size. A picture that had to go is still known for as long as
/// something shows it, so it is never read twice at the same time.
/// </summary>
/// <param name="capacity">The most bytes to hold on to.</param>
internal sealed class PictureMemory(long capacity)
{
    private const int BytesPerPixel = 4;

    /// <summary>One picture may take this part of the space at most, or a background would push out all covers.</summary>
    private const int LargestPart = 4;

    private readonly Lock _lock = new();
    private readonly LinkedList<(PictureKey Key, BitmapSource Picture)> _recent = new();
    private readonly Dictionary<PictureKey, LinkedListNode<(PictureKey Key, BitmapSource Picture)>> _held = [];
    private readonly Dictionary<PictureKey, WeakReference<BitmapSource>> _shown = [];

    public long Size { get; private set; }

    public BitmapSource? Find(PictureKey key)
    {
        lock (_lock)
        {
            if (_held.TryGetValue(key, out var node))
            {
                _recent.Remove(node);
                _recent.AddFirst(node);
                return node.Value.Picture;
            }

            return _shown.TryGetValue(key, out var shown) && shown.TryGetTarget(out var picture) ? picture : null;
        }
    }

    public void Keep(PictureKey key, BitmapSource picture)
    {
        lock (_lock)
        {
            _shown[key] = new WeakReference<BitmapSource>(picture);
            if (SizeOf(picture) > capacity / LargestPart || _held.ContainsKey(key))
            {
                return;
            }

            _held[key] = _recent.AddFirst((key, picture));
            Size += SizeOf(picture);
            while (Size > capacity)
            {
                var (oldest, dropped) = _recent.Last!.Value;
                _recent.RemoveLast();
                _held.Remove(oldest);
                Size -= SizeOf(dropped);
            }
        }
    }

    /// <summary>Lets go of everything that isn't on the screen.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _recent.Clear();
            _held.Clear();
            Size = 0;
            foreach (var (key, shown) in _shown.ToList())
            {
                if (!shown.TryGetTarget(out _))
                {
                    _shown.Remove(key);
                }
            }
        }
    }

    private static long SizeOf(BitmapSource picture) => (long)picture.PixelWidth * picture.PixelHeight * BytesPerPixel;
}

/// <summary>One picture at one size.</summary>
/// <param name="Source">The file or web address it comes from.</param>
/// <param name="Width">How many pixels wide it is wanted.</param>
/// <param name="IsLogo">Whether its empty border is cut off.</param>
internal readonly record struct PictureKey(string Source, int Width, bool IsLogo);
