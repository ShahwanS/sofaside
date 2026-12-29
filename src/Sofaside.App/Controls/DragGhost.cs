using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sofaside.App.Controls;

/// <summary>The picture of an item that follows the mouse during a drag.</summary>
internal sealed class DragGhost : Adorner
{
    private readonly AdornerLayer _layer;
    private readonly RenderTargetBitmap _picture;
    private readonly Size _size;
    private readonly Vector _grabbedAt;
    private Point _mouse;

    private DragGhost(AdornerLayer layer, UIElement list, FrameworkElement item, Vector grabbedAt)
        : base(list)
    {
        _layer = layer;
        _size = item.RenderSize;
        _grabbedAt = grabbedAt;
        _picture = TakePicture(item);
        IsHitTestVisible = false;
        Opacity = 0.92;
    }

    public static DragGhost Show(UIElement list, FrameworkElement item, Vector grabbedAt)
    {
        var layer = AdornerLayer.GetAdornerLayer(list)
            ?? throw new InvalidOperationException("Dragging needs an adorner layer above the list.");
        var ghost = new DragGhost(layer, list, item, grabbedAt);
        layer.Add(ghost);
        return ghost;
    }

    public void MoveTo(Point mouse)
    {
        _mouse = mouse;
        InvalidateVisual();
    }

    public void Remove() => _layer.Remove(this);

    protected override void OnRender(DrawingContext drawingContext) =>
        drawingContext.DrawImage(_picture, new Rect(_mouse - _grabbedAt, _size));

    private static RenderTargetBitmap TakePicture(FrameworkElement item)
    {
        var dpi = VisualTreeHelper.GetDpi(item);
        var picture = new RenderTargetBitmap(
            (int)Math.Ceiling(item.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(item.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new VisualBrush(item), null, new Rect(item.RenderSize));
        }

        picture.Render(visual);
        return picture;
    }
}
