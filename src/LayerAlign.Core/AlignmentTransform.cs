namespace LayerAlign.Core;

public readonly record struct AlignmentTransform(double A, double B, double X, double Y)
{
    public static AlignmentTransform Identity => new(1, 0, 0, 0);
    public double Scale => double.Hypot(A, B);
    public double RotationDegrees => Math.Atan2(B, A) * 180 / Math.PI;
    public ImagePoint Apply(ImagePoint p) => new(A * p.X - B * p.Y + X, B * p.X + A * p.Y + Y);

    public static AlignmentTransform Between(ImageLayer source, ImageLayer target)
    {
        Validate(source);
        Validate(target);
        var s1 = source.Point1!.Value;
        var s2 = source.Point2!.Value;
        var t1 = target.Point1!.Value;
        var t2 = target.Point2!.Value;
        var sx = s2.X - s1.X;
        var sy = s2.Y - s1.Y;
        var tx = t2.X - t1.X;
        var ty = t2.Y - t1.Y;
        var sourceLength = double.Hypot(sx, sy);
        var targetLength = double.Hypot(tx, ty);
        var scale = targetLength / sourceLength;
        var a = scale * ((tx / targetLength) * (sx / sourceLength) + (ty / targetLength) * (sy / sourceLength));
        var b = scale * ((ty / targetLength) * (sx / sourceLength) - (tx / targetLength) * (sy / sourceLength));
        var result = new AlignmentTransform(a, b, t1.X - a * s1.X + b * s1.Y, t1.Y - b * s1.X - a * s1.Y);
        if (!double.IsFinite(result.A) || !double.IsFinite(result.B) ||
            !double.IsFinite(result.X) || !double.IsFinite(result.Y))
            throw new InvalidOperationException($"Слишком большое преобразование слоя «{source.Name}».");
        return result;
    }

    public static void Validate(ImageLayer layer)
    {
        if (layer.Point1 is not { } p1 || layer.Point2 is not { } p2)
            throw new InvalidOperationException($"Установите две точки слоя «{layer.Name}».");
        if (!double.IsFinite(p1.X) || !double.IsFinite(p1.Y) ||
            !double.IsFinite(p2.X) || !double.IsFinite(p2.Y))
            throw new InvalidOperationException($"Некорректные точки слоя «{layer.Name}».");
        if (double.Hypot(p2.X - p1.X, p2.Y - p1.Y) < 0.001)
            throw new InvalidOperationException($"Точки слоя «{layer.Name}» должны различаться.");
    }
}
