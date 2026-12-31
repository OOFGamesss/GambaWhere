using System.Numerics;

namespace GambaWhere.UI.Components;

public static class CircleImage
{
    public static (Vector2 Uv0, Vector2 Uv1) CoverUv(int width, int height, float targetAspect)
    {
        if (width <= 0 || height <= 0 || targetAspect <= 0f || float.IsNaN(targetAspect))
            return (Vector2.Zero, Vector2.One);

        var sourceAspect = (float)width / height;

        if (sourceAspect > targetAspect)
        {
            var visible = targetAspect / sourceAspect;
            var off = (1f - visible) * 0.5f;
            return (new Vector2(off, 0f), new Vector2(1f - off, 1f));
        }

        if (sourceAspect < targetAspect)
        {
            var visible = sourceAspect / targetAspect;
            var off = (1f - visible) * 0.5f;
            return (new Vector2(0f, off), new Vector2(1f, 1f - off));
        }

        return (Vector2.Zero, Vector2.One);
    }
}
