// Silk threads, seals, and sashes for Bellheart Arena. Coordinates are in UI design pixels and rendered offline to transparent textures.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class Ornaments
{
    static string folder;
    static Graphics g;
    static readonly Color Ivory = C("f8f3de"), Pewter = C("a9bdc1"), Gold = C("f3cf8c");
    static Color C(string hex, int alpha = 255) => Color.FromArgb(alpha, ColorTranslator.FromHtml("#" + hex));
    static Color A(Color c, int alpha) => Color.FromArgb(alpha, c);
    static void Sheet(string name, int w, int h, int scale, Action draw)
    {
        using (var bmp = new Bitmap(w * scale, h * scale, PixelFormat.Format32bppArgb))
        using (g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.ScaleTransform(scale, scale);
            draw();
            bmp.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
        }
    }

    static void At(float x, float y, float sx, float sy, Action draw, float rotation = 0)
    {
        var save = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(rotation);
        g.ScaleTransform(sx, sy);
        draw();
        g.Restore(save);
    }
    static void Mirror(float x, float y, Action draw)
    {
        At(x, y, 1, 1, draw);
        At(x, y, -1, 1, draw);
    }
    static GraphicsPath PathOf(params float[] p)
    {
        var path = new GraphicsPath();
        for (int i = 2; i + 5 < p.Length; i += 6)
            path.AddBezier(p[i - 2], p[i - 1], p[i], p[i + 1], p[i + 2], p[i + 3], p[i + 4], p[i + 5]);
        return path;
    }
    static void Curve(Color c, float w, params float[] p)
    {
        using (var pen = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var path = PathOf(p)) g.DrawPath(pen, path);
    }
    static void Shape(Color c, params float[] p)
    {
        using (var path = PathOf(p))
        using (var brush = new SolidBrush(c)) g.FillPath(brush, path);
    }
    static void Line(Color c, float w, float x1, float y1, float x2, float y2)
    {
        using (var pen = new Pen(c, w)) g.DrawLine(pen, x1, y1, x2, y2);
    }
    static void Dot(Color c, float x, float y, float r)
    {
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
    }
    static void Ring(Color c, float w, float x, float y, float rx, float ry)
    {
        using (var pen = new Pen(c, w)) g.DrawEllipse(pen, x - rx, y - ry, rx * 2, ry * 2);
    }
    static void Gem(Color c, float x, float y, float w, float h)
    {
        using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { new PointF(x - w, y), new PointF(x, y - h), new PointF(x + w, y), new PointF(x, y + h) });
    }
    static void Glow(Color c, float x, float y, float rx, float ry)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
            using (var b = new PathGradientBrush(path))
            {
                b.CenterPoint = new PointF(x, y);
                b.CenterColor = c;
                b.SurroundColors = new[] { A(c, 0) };
                g.FillPath(b, path);
            }
        }
    }
    static void FadeLine(float x, float y, float w, Color c, float height = 1f)
    {
        using (var b = new LinearGradientBrush(new PointF(x, y), new PointF(x + w, y), A(c, 0), c))
        {
            b.InterpolationColors = new ColorBlend
            {
                Colors = new[] { A(c, 0), A(c, c.A / 2), c, A(c, c.A / 2), A(c, 0) },
                Positions = new[] { 0f, .15f, .5f, .85f, 1f }
            };
            g.FillRectangle(b, x, y, w, height);
        }
    }
    static void Spark(Color c, float x, float y, float r)
    {
        At(x, y, r, r, () =>
        {
            Shape(c, 0, -1, .04f, -.14f, .08f, -.06f, .61f, 0, .08f, .06f, .04f, .14f, 0, 1,
                -.04f, .14f, -.08f, .06f, -.61f, 0, -.08f, -.06f, -.04f, -.14f, 0, -1);
        });
    }

    // Mirrored top/bottom main border; layered curves form hanging silk threads and spindles at the corners.
    static void Corner()
    {
        var bright = A(Ivory, 180);
        var stroke = A(Pewter, 148);
        Curve(stroke, .9f, 12, 231, 12, 105, 14, 40, 77, 24, 128, 11, 224, 15, 365, 13);
        Curve(A(Pewter, 82), .7f, 18, 303, 12, 193, 14, 120, 31, 74, 45, 36, 77, 17, 133, 11);
        Curve(bright, .85f, 31, 178, 21, 110, 26, 42, 100, 27, 142, 18, 195, 19, 268, 16);
        Curve(stroke, .6f, 6, 136, 29, 86, 11, 12, 135, 18);
        Curve(A(Pewter, 205), 1, 18, 69, 26, 49, 65, 46, 67, 22, 68, 9, 52, 7, 49, 18, 47, 28, 63, 32, 60, 18);
        Curve(bright, 1.1f, 69, 21, 55, 54, 24, 46, 20, 37, 14, 22, 31, 16, 35, 24, 40, 34, 24, 37, 25, 29);
        Shape(bright, 15, 13, 18, 22, 39, 21, 41, 42, 37, 29, 22, 32, 15, 13);
        Shape(A(Ivory, 156), 43, 43, 44, 22, 34, 17, 27, 12, 41, 15, 48, 23, 43, 43);
        Shape(bright, 44, 43, 32, 60, 39, 77, 17, 93, 35, 73, 21, 60, 44, 43);
        Shape(stroke, 50, 45, 79, 25, 106, 36, 134, 18, 113, 39, 79, 29, 50, 45);
        Dot(Ivory, 43, 43, 2.1f);
        Gem(Ivory, 18, 104, 2, 5);
        Dot(Pewter, 18, 114, 1);
        Gem(Pewter, 84, 18, 3, 1.6f);
        Dot(bright, 98, 17, 1.3f);
        for (int i = 0; i < 5; i++) Dot(A(Pewter, 150 - i * 19), 24, 100 + i * 9, 1 - i * .09f);
    }

    // Flourishes flanking the title; contour origin faces the center.
    static void Flourish(Color c)
    {
        Curve(c, 1.2f, 0, 0, 32, 0, 54, -4, 79, -11, 117, -23, 147, 1, 204, 0);
        Curve(c, .8f, 3, 4, 55, 5, 93, -12, 112, -25, 126, -35, 110, -41, 107, -31,
            105, -22, 127, -14, 149, -12);
        Curve(c, 1, 32, 2, 64, 4, 73, 19, 93, 13, 105, 9, 101, -2, 93, 1, 86, 4, 94, 10, 96, 5);
        Shape(c, 9, 0, 39, 0, 33, -20, 58, -20, 38, -16, 43, 0, 9, 0);
        Shape(c, 44, 1, 78, 2, 119, -24, 155, -11, 121, -28, 78, -3, 44, 1);
        Shape(c, 98, -10, 130, -9, 142, 5, 170, 2, 138, 10, 126, -7, 98, -10);
        Shape(c, 48, 3, 64, 6, 65, 19, 80, 20, 59, 22, 62, 9, 48, 3);
        Gem(c, 3, 0, 4, 2.2f);
        Dot(c, 20, 6, 1.5f);
        Dot(c, 61, -20, 1.2f);
        Dot(c, 67, -20, .8f);
        Dot(c, 177, 3, 1.2f);
        Dot(c, 185, 2, 1);
    }
    static void Panel()
    {
        using (var p = PathOf(589, 7, 912, 7, 1130, 3, 1160, 24, 1178, 41, 1174, 187, 1174, 330,
            1174, 473, 1178, 619, 1160, 636, 1130, 657, 912, 653, 590, 653,
            268, 653, 50, 657, 20, 636, 2, 619, 6, 473, 6, 330,
            6, 187, 2, 41, 20, 24, 50, 3, 268, 7, 589, 7))
        using (var b = new LinearGradientBrush(new Rectangle(0, 0, 1180, 660), C("0c1720", 250), C("080c14", 252), 90))
        {
            g.FillPath(b, p);
            var saved = g.Save();
            g.SetClip(p);
            Glow(C("243d48", 134), 240, 120, 555, 390);
            Glow(C("40202b", 114), 875, 360, 345, 380);
            Glow(C("1c303f", 116), 950, 30, 430, 295);
            Glow(C("1d262f", 100), 383, 658, 470, 225);
            var rnd = new Random(2306);
            for (int i = 0; i < 1450; i++)
            {
                float x = rnd.Next(9, 1171), y = rnd.Next(12, 651), r = (float)rnd.NextDouble();
                if (i < 34) Glow(A(Gold, 30), x, y, 7, 7);
                Dot(A(Ivory, rnd.Next(10, 68)), x, y, r * r * .7f + .14f);
            }
            for (int i = 0; i < 7; i++)
            {
                Curve(C("9dc4cc", 25 - i * 2), .68f, 4, 510 + i * 16, 320, 751 - i * 22, 536 + i * 41, 676, 1180, 455 + i * 24);
                Curve(C("9dc4cc", 22 - i * 2), .6f, 0, 80 + i * 25, 640, -64 + i * 28, 745, 303 - i * 38, 1180, 55 + i * 25);
            }
            g.Restore(saved);
        }
        foreach (int y in new[] { 0, 660 })
            foreach (int x in new[] { 0, 1180 })
                At(x, y, x == 0 ? 1 : -1, y == 0 ? 1 : -1, Corner);
        var stroke = A(Pewter, 119);
        FadeLine(69, 13, 1042, stroke, .9f);
        FadeLine(69, 646, 1042, stroke, .9f);
        foreach (int x in new[] { 12, 1168 })
        {
            Line(stroke, .6f, x, 177, x, 483);
            Gem(A(Ivory, 200), x, 330, 2.2f, 13);
            Dot(Ivory, x, 312, 1.1f);
            Dot(Ivory, x, 348, 1.1f);
        }
        Mirror(590, 60, () => At(140, 1, .75f, .76f, () => Flourish(A(Ivory, 220))));
        Mirror(590, 12, () =>
        {
            Curve(A(Ivory, 148), 1, 0, 15, 8, -1, 25, 8, 54, 1, 65, -2, 72, -1, 95, 1);
            Shape(A(Ivory, 196), 0, 14, 9, 4, 16, 9, 29, 5, 16, 12, 10, 8, 0, 14);
        });
        Gem(Ivory, 590, 21, 3, 7);
        Dot(Ivory, 590, 10, 1.5f);
        FadeLine(25, 101, 1130, A(Ivory, 118));
        FadeLine(25, 599, 1130, A(Ivory, 108));
        foreach (int y in new[] { 101, 599 })
        {
            Gem(Ivory, 590, y, 5, 2.4f);
            Dot(Ivory, 580, y, .95f); Dot(Ivory, 600, y, .95f);
        }
        foreach (int y in new[] { 110, 588 })
            At(627, y, 1, y == 110 ? 1 : -1, () =>
            {
                Mirror(0, 0, () => Curve(A(Pewter, 164), .76f, 0, 0, 0, 21, 23, 24, 0, 55));
                Gem(A(Ivory, 211), 0, 23, 2.5f, 8); Dot(Ivory, 0, 38, 1);
                Line(A(Pewter, 100), .74f, 0, 44, 0, 239);
            });
        for (int k = 0; k < 9; k++) FadeLine(45, 163 + k * 47, 563, A(Pewter, k == 8 ? 105 : 44), .7f);
        foreach (int x in new[] { 60, 1120 })
            At(x, 621, x == 60 ? 1 : -1, -1, () => At(0, 0, .34f, .34f, () => Flourish(A(Ivory, 160))));
    }

    // Four binding seals use distinct silhouettes so they remain distinguishable at list size.
    static readonly Color W = Color.White;
    static void Life()
    {
        At(32, 34, 1, 1, () =>
        {
            Mirror(0, 0, () =>
            {
                Shape(W, 0, 25, 6, 15, 29, 13, 27, -12, 23, -3, 9, 0, 0, 25);
                Shape(W, 2, 9, 6, -5, 19, -12, 16, -26, 27, -11, 14, -5, 2, 9);
                Curve(W, 1.6f, 2, 26, 15, 19, 26, 17, 29, 3);
                Dot(W, 22, 15, 1.65f);
            });
            Shape(W, 0, -30, -9, -16, -5, -6, 0, 6, 5, -6, 9, -16, 0, -30);
            Gem(W, 0, 12, 2.5f, 4.5f);
            Dot(W, 0, 24, 2.2f);
        });
    }
    static void Charm()
    {
        Mirror(32, 30, () =>
        {
            Curve(W, 3, 0, -24, 11, -13, 23, -18, 23, -4, 23, 7, 14, 10, 12, 3);
            Curve(W, 1.7f, 1, -18, 9, -12, 13, -11, 12, -5);
            Shape(W, 0, 25, 9, 6, 29, 22, 28, -8, 23, 10, 8, 4, 0, 25);
            Shape(W, 0, 17, 5, 12, 18, 12, 12, -1, 10, 9, 3, 6, 0, 17);
            Dot(W, 17, -2, 2.5f);
            Dot(W, 17, 20, 2.3f);
        });
        Ring(W, 2, 32, 6, 4, 4);
        Gem(W, 32, 27, 7, 12);
        Dot(W, 32, 59, 3);
    }
    static void Silk()
    {
        Mirror(32, 32, () =>
        {
            Shape(W, 0, -22, 6, -22, 13, -22, 20, -27, 15, -16, 7, -17, 0, -17);
            Shape(W, 0, 22, 8, 22, 15, 23, 20, 27, 16, 17, 8, 17, 0, 17);
            Curve(W, 2, 15, -20, 9, -8, 9, 9, 15, 20);
            Dot(W, 22, -27, 2); Dot(W, 22, 27, 2);
        });
        for (int y = -10; y <= 15; y += 6) Curve(W, 3.8f, 22, y + 32, 30, y + 30, 34, y + 29, 42, y + 27);
        Curve(W, 2.8f, 4, 29, 4, 49, 52, 2, 58, 25, 61, 33, 54, 35, 53, 30);
        Curve(W, 1.5f, 59, 33, 52, 39, 47, 40, 41, 42);
        Dot(W, 4, 29, 2.6f);
    }
    static void Needle()
    {
        At(32, 32, 1, 1, () =>
        {
            Shape(W, 0, -37, -2, -13, -2, -5, -4, 13, -5, 19, -8, 27, -4, 32,
                -1, 36, 1, 36, 4, 32, 8, 27, 5, 19, 4, 13, 2, -5, 2, -13, 0, -37,
                0, -37, 0, -37, 0, -37);
            Mirror(0, 0, () =>
            {
                Shape(W, 1, 12, 8, 14, 10, 6, 17, 4, 10, 12, 14, 17, 1, 16);
                Curve(W, 1.7f, 8, -2, 13, -3, 17, -9, 14, -14, 10, -21, 5, -12, 9, -11);
                Dot(W, 9, -11, 2);
            });
            Curve(W, 2, -17, -20, -24, 16, 30, -15, 18, 18, 15, 27, 6, 29, 2, 26);
            var old = g.CompositingMode;
            g.CompositingMode = CompositingMode.SourceCopy;
            using (var b = new SolidBrush(Color.Transparent)) g.FillEllipse(b, -1.75f, 18, 3.5f, 11);
            g.CompositingMode = old;
        }, 38);
    }
    // Wishwall icon uses bronze-gold and dark red enamel, sharing the same silhouette as the hall's white bell mark.
    static void Wish()
    {
        var ink = C("160f1a");
        var copper = C("92523b");
        var rim = C("c78b4a");
        var light = C("ffdc94");
        Mirror(40, 40, () =>
        {
            Shape(ink, 0, -37, 9, -25, 30, -24, 29, -2, 29, 16, 9, 26, 0, 37);
            Curve(copper, 3, 0, -34, 9, -22, 27, -22, 26, -2, 26, 16, 9, 25, 0, 33);
            Curve(Gold, 1.1f, 0, -35, 9, -23, 28, -23, 27, -2, 27, 16, 9, 26, 0, 34);
            Shape(rim, 1, -24, 9, -20, 23, -19, 22, 0, 18, -11, 10, -10, 1, -24);
            Curve(light, 1.7f, 4, -22, 11, -18, 17, -18, 20, -10);
            Shape(copper, 0, 21, 12, 13, 22, 5, 22, -4, 27, 7, 13, 19, 0, 21);
            Curve(light, 1.25f, 5, 18, 13, 15, 20, 10, 22, 2);
            Curve(ink, 4.6f, 4, 30, 17, 21, 36, 13, 35, -5, 34, -17, 28, -16, 31, -9);
            Curve(rim, 2.1f, 4, 30, 17, 21, 36, 13, 35, -5, 34, -17, 28, -16, 31, -9);
            Curve(light, 1, 27, 13, 34, 6, 37, -8, 33, -12);
            Dot(Gold, 31, -9, 2.4f);
        });
        Glow(C("d95e36", 155), 40, 39, 22, 20);
        HighlightBell();
        Gem(rim, 40, 8, 4.4f, 7.6f);
        Gem(light, 40, 6, 2.6f, 5);
        Gem(copper, 40, 65, 4, 6);
        Gem(Gold, 40, 65, 2, 4);
        Gem(Gold, 40, 74, 3.2f, 5);
        Dot(ink, 40, 52, 5);
        Dot(C("c63d47"), 40, 51, 3.6f);
        Dot(C("ffc6a5"), 39, 50, 1.7f);
    }
    static void HighlightBell()
    {
        using (var body = PathOf(40, 27, 27, 27, 31, 39, 23, 46, 34, 45, 46, 45, 57, 46,
            49, 39, 53, 27, 40, 27))
        using (var shine = new LinearGradientBrush(new PointF(26, 36), new PointF(54, 36), Ivory, Gold))
        using (var line = new Pen(C("211522"), 2))
        {
            shine.InterpolationColors = new ColorBlend
            {
                Colors = new[] { C("b0713e"), Ivory, Gold, C("975538"), C("d2924e") },
                Positions = new[] { 0f, .28f, .51f, .78f, 1f }
            };
            g.DrawPath(line, body);
            g.FillPath(shine, body);
        }
        Curve(C("7d3e2b"), 1.5f, 28, 42, 32, 41, 48, 41, 52, 42);
        Curve(Ivory, 1.6f, 32, 36, 33, 32, 34, 31, 37, 30);
        Ring(Gold, 1.8f, 40, 25, 2.8f, 3.4f);
    }
    static void Bell()
    {
        Mirror(40, 40, () =>
        {
            Curve(W, 2, 0, -35, 7, -24, 29, -23, 28, -2, 28, 16, 8, 27, 0, 36);
            Shape(W, 1, -23, 8, -20, 23, -19, 22, 1, 19, -10, 9, -10, 1, -23);
            Shape(W, 1, 16, 11, 13, 25, 2, 21, -4, 28, 4, 15, 17, 1, 16);
            Curve(W, 1.3f, 3, 28, 16, 22, 36, 14, 35, -5, 36, -16, 29, -16, 31, -9);
            Dot(W, 31, -9, 2.4f);
            Shape(W, 0, -12, 13, -12, 8, 1, 16, 7, 11, 6, 4, 6, 0, 6);
        });
        Gem(W, 40, 8, 3.6f, 6.5f);
        Gem(W, 40, 60, 2.5f, 5);
        Gem(W, 40, 74, 3.6f, 5.5f);
        Dot(W, 40, 50, 3.2f);
        Dot(W, 40, 24, 2.4f);
    }
    static void Sun()
    {
        Glow(A(W, 111), 80, 80, 77, 77);
        for (int k = 0; k < 48; k++)
        {
            At(80, 80, 1, 1, () =>
            {
                float length = k % 6 == 0 ? 72 : k % 3 == 0 ? 62 : k % 2 == 0 ? 50 : 46;
                Shape(A(W, k % 3 == 0 ? 231 : 115), 0, -length, -.15f, -46, -1.3f, -38, 0, -33, 1.3f, -38, .15f, -46, 0, -length);
                if (k % 3 == 0) Dot(A(W, 235), 0, -56, 1.3f);
            }, k * 7.5f);
        }
        Ring(A(W, 165), 1, 80, 80, 37, 37);
        Ring(A(W, 68), .8f, 80, 80, 40, 40);
        for (int k = 0; k < 8; k++)
            At(80, 80, 1, 1, () => Spark(W, 0, -68, 7), k * 45f);
    }

    static void LockFrame(bool on)
    {
        Color main = on ? Gold : Pewter;
        using (var path = PathOf(52, 4, 63, 16, 96, 14, 96, 46, 96, 95, 98, 113, 52, 130,
            6, 113, 8, 95, 8, 46, 8, 14, 41, 16, 52, 4))
        using (var b = new LinearGradientBrush(new Rectangle(4, 4, 96, 126), on ? C("842c39") : C("1a2935"), on ? C("3f1322") : C("101823"), 90))
        using (var pen = new Pen(A(main, on ? 252 : 149), on ? 1.3f : .85f))
        {
            g.FillPath(b, path); g.DrawPath(pen, path);
        }
        if (on) Glow(C("ee9744", 68), 52, 44, 51, 51);
        Mirror(52, 0, () =>
        {
            Curve(A(main, on ? 232 : 100), .8f, 0, 10, 13, 21, 39, 14, 39, 49, 39, 90, 44, 106, 0, 124);
            Curve(A(main, on ? 190 : 90), .92f, 0, 12, 17, 18, 39, 20, 48, 40);
            Shape(A(main, on ? 230 : 142), 44, 52, 51, 73, 35, 86, 45, 103, 40, 81, 58, 78, 44, 52);
            Curve(A(main, 153), .9f, 41, 82, 37, 90, 29, 90, 33, 84, 35, 82, 38, 83, 36, 86);
            Dot(A(main, on ? 245 : 100), 43, 44, 1.5f);
        });
        Gem(main, 52, 7, 2.6f, 6); Gem(main, 52, 125, 2.5f, 5.5f);
        if (on)
        {
            Glow(A(Ivory, 98), 52, 7, 16, 12);
            Spark(Ivory, 52, 8, 7);
            Dot(Ivory, 52, 117, 1.4f);
        }
        FadeLine(14, 69, 76, A(main, on ? 172 : 89), .8f);
    }
    static void Row()
    {
        Glow(C("6fadb6", 83), 285, 24, 298, 40);
        Glow(C("9dbcca", 60), 105, 24, 115, 26);
        FadeLine(7, 1.5f, 556, A(Ivory, 164), .8f);
        FadeLine(7, 45.5f, 556, A(Ivory, 164), .8f);
        Mirror(285, 24, () => At(268, 0, 1, 1, () =>
        {
            Shape(Ivory, 0, 0, 12, -2, 12, -14, 16, -18, 12, -9, 20, -5, 12, 0, 20, 5, 12, 9, 16, 18, 12, 14, 12, 2, 0, 0);
            Dot(Ivory, 1, 0, 1.6f);
            Curve(A(Ivory, 189), 1, -23, -22, -9, -22, 4, -23, 10, -12);
            Curve(A(Ivory, 189), 1, -23, 22, -9, 22, 4, 23, 10, 12);
        }));
    }
    static void Sash()
    {
        using (var p = PathOf(8, 33, 36, 22, 22, 7, 94, 7, 181, 7, 215, 5, 240, 5,
            264, 5, 300, 7, 386, 7, 458, 7, 444, 22, 472, 33, 444, 44, 458, 59, 386, 59,
            300, 59, 265, 61, 240, 61, 215, 61, 180, 59, 94, 59, 22, 59, 36, 44, 8, 33))
        using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 480, 66), C("993949"), C("511724"), 90))
        using (var outline = new Pen(A(Gold, 210), 1.2f))
        {
            g.FillPath(brush, p); g.DrawPath(outline, p);
        }
        Glow(C("df6753", 91), 240, 25, 190, 30);
        Mirror(240, 33, () =>
        {
            foreach (int sign in new[] { -1, 1 }) At(0, 0, 1, sign, () =>
            {
                Curve(A(Ivory, 167), .9f, 64, 20, 156, 19, 174, 34, 196, 11, 205, 2, 192, 2, 194, 10);
                Shape(A(Gold, 220), 214, 0, 206, 10, 197, 24, 172, 29, 201, 28, 213, 10, 225, 0);
                Curve(A(Gold, 165), .8f, 153, 29, 203, 34, 214, -2, 229, 4);
            });
            Gem(Ivory, 224, 0, 7, 3);
            Dot(Ivory, 233, 0, 1.6f); Dot(Ivory, 237, 0, .82f);
        });
        FadeLine(144, 9, 192, A(Ivory, 171));
        FadeLine(144, 57, 192, A(Ivory, 135));
    }
    static void Scroll()
    {
        Mirror(160, 26, () =>
        {
            FadeLine(10, 0, 141, A(W, 113), 1);
            At(36, 0, .56f, .55f, () => Flourish(A(W, 215)));
        });
    }
    static void Plaque()
    {
        Glow(C("030710", 245), 180, 50, 181, 67);
        Glow(C("030710", 212), 180, 50, 186, 79);
        FadeLine(3, 8, 354, A(W, 150), .98f);
        FadeLine(3, 92, 354, A(W, 134), .98f);
        foreach (int y in new[] { 8, 92 })
        {
            Gem(Ivory, 180, y, 4, 2);
            Dot(Ivory, 170, y, 1); Dot(Ivory, 190, y, 1);
        }
    }
    static void Main(string[] args)
    {
        folder = args[0];
        Sheet("hall", 1180, 660, 2, Panel);
        Sheet("life", 64, 64, 3, Life);
        Sheet("charm", 64, 64, 3, Charm);
        Sheet("silk", 64, 64, 3, Silk);
        Sheet("needle", 64, 64, 3, Needle);
        Sheet("bell", 80, 80, 3, Bell);
        Sheet("wish", 80, 80, 3, Wish);
        Sheet("sun", 160, 160, 2, Sun);
        Sheet("lock", 104, 134, 3, () => LockFrame(false));
        Sheet("bound", 104, 134, 3, () => LockFrame(true));
        Sheet("row", 570, 48, 2, Row);
        Sheet("sash", 480, 66, 2, Sash);
        Sheet("scroll", 320, 52, 2, Scroll);
        Sheet("plaque", 360, 100, 2, Plaque);
        Sheet("glow", 160, 160, 2, () => Glow(W, 80, 80, 78, 78));
    }
}
