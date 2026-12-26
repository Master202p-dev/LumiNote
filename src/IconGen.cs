using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace LumiNoteTools
{
    class IconGen
    {
        static int Main(string[] args)
        {
            string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
            string buildDir = Path.Combine(root, "build");
            string assetsDir = Path.Combine(root, "docs", "assets");
            Directory.CreateDirectory(buildDir);
            Directory.CreateDirectory(assetsDir);

            // Render high-res app icon (512x512)
            using (Bitmap app512 = RenderIcon(512, false))
            {
                app512.Save(Path.Combine(assetsDir, "icon.png"), ImageFormat.Png);
            }

            // Multi-size .ico files
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
            SaveIco(Path.Combine(buildDir, "icon.ico"), sizes, false);
            SaveIco(Path.Combine(buildDir, "setup.ico"), sizes, true);

            Console.WriteLine("Icons generated successfully.");
            return 0;
        }

        static void SaveIco(string path, int[] sizes, bool isSetup)
        {
            List<byte[]> pngFrames = new List<byte[]>();
            foreach (int sz in sizes)
            {
                using (Bitmap bmp = RenderIcon(sz, isSetup))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngFrames.Add(ms.ToArray());
                }
            }

            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                // ICONDIR
                bw.Write((ushort)0); // reserved
                bw.Write((ushort)1); // type = icon
                bw.Write((ushort)sizes.Length);

                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)0); // palette
                    bw.Write((byte)0); // reserved
                    bw.Write((ushort)1); // planes
                    bw.Write((ushort)32); // bpp
                    bw.Write((uint)pngFrames[i].Length);
                    bw.Write((uint)offset);
                    offset += pngFrames[i].Length;
                }

                for (int i = 0; i < pngFrames.Count; i++)
                {
                    bw.Write(pngFrames[i]);
                }
            }
        }

        static Bitmap RenderIcon(int size, bool isSetup)
        {
            // Supersample for ultra-crisp anti-aliasing
            int canvas = size < 128 ? 512 : size;
            Bitmap hi = new Bitmap(canvas, canvas, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(hi))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.Transparent);

                float s = canvas / 512f;
                RectangleF sq = new RectangleF(24f * s, 24f * s, 464f * s, 464f * s);
                float radius = 108f * s;

                using (GraphicsPath clip = RoundedRect(sq, radius))
                {
                    g.SetClip(clip);

                    // Deep obsidian macOS Sequoia background gradient
                    using (LinearGradientBrush bg = new LinearGradientBrush(
                        new PointF(sq.Left, sq.Top),
                        new PointF(sq.Right, sq.Bottom),
                        Color.FromArgb(255, 22, 25, 38),
                        Color.FromArgb(255, 10, 11, 18)))
                    {
                        g.FillRectangle(bg, sq);
                    }

                    // Silky multi-stop ambient glows (Apple mesh aesthetic)
                    DrawGlow(g, 115f * s, 105f * s, 320f * s, Color.FromArgb(155, 10, 132, 255));
                    DrawGlow(g, 415f * s, 410f * s, 340f * s, Color.FromArgb(160, 191, 90, 242));
                    DrawGlow(g, 385f * s, 100f * s, 260f * s, Color.FromArgb(135, 255, 159, 10));

                    // Back stacked glass note card (subtle tilted sheet for depth)
                    GraphicsState st = g.Save();
                    g.TranslateTransform(256f * s, 258f * s);
                    g.RotateTransform(-7f);
                    RectangleF backCard = new RectangleF(-136f * s, -148f * s, 272f * s, 298f * s);
                    using (GraphicsPath bp = RoundedRect(backCard, 40f * s))
                    {
                        using (SolidBrush bb = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                            g.FillPath(bb, bp);
                        using (Pen bpen = new Pen(Color.FromArgb(75, 255, 255, 255), 2.5f * s))
                            g.DrawPath(bpen, bp);
                    }
                    g.Restore(st);

                    // Main frosted glass note card
                    RectangleF card = new RectangleF(118f * s, 104f * s, 276f * s, 304f * s);
                    float cardR = 44f * s;

                    // Drop shadow under card
                    using (GraphicsPath cShadow = RoundedRect(new RectangleF(card.X + 4f * s, card.Y + 14f * s, card.Width, card.Height), cardR))
                    using (SolidBrush csb = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
                        g.FillPath(csb, cShadow);

                    using (GraphicsPath cp = RoundedRect(card, cardR))
                    {
                        g.SetClip(cp);
                        // Card body translucent white glass
                        using (LinearGradientBrush cb = new LinearGradientBrush(
                            new PointF(card.Left, card.Top),
                            new PointF(card.Right, card.Bottom),
                            Color.FromArgb(245, 250, 251, 255),
                            Color.FromArgb(228, 226, 232, 248)))
                        {
                            g.FillRectangle(cb, card);
                        }

                        // Warm Amber-Gold header strip (iconic nod to Xiaomi Notes!)
                        RectangleF header = new RectangleF(card.X, card.Y, card.Width, 74f * s);
                        using (LinearGradientBrush hb = new LinearGradientBrush(
                            new PointF(header.Left, header.Top),
                            new PointF(header.Right, header.Bottom),
                            Color.FromArgb(255, 255, 196, 61),
                            Color.FromArgb(255, 255, 140, 20)))
                        {
                            g.FillRectangle(hb, header);
                        }

                        // Subtle glass sheen across header
                        using (LinearGradientBrush hs = new LinearGradientBrush(
                            new PointF(header.Left, header.Top),
                            new PointF(header.Left, header.Bottom),
                            Color.FromArgb(100, 255, 255, 255),
                            Color.FromArgb(0, 255, 255, 255)))
                        {
                            g.FillRectangle(hs, header.X, header.Y, header.Width, header.Height * 0.55f);
                        }

                        // Three subtle note rings/dots in amber header
                        for (int i = 0; i < 3; i++)
                        {
                            float cx = card.X + 42f * s + i * 24f * s;
                            float cy = card.Y + 37f * s;
                            using (SolidBrush db = new SolidBrush(Color.FromArgb(130, 255, 255, 255)))
                                g.FillEllipse(db, cx - 5.5f * s, cy - 5.5f * s, 11f * s, 11f * s);
                        }

                        // Delicate divider lines on note card
                        using (Pen linePen = new Pen(Color.FromArgb(30, 30, 45, 80), 2f * s))
                        {
                            g.DrawLine(linePen, card.X + 28f * s, card.Y + 132f * s, card.Right - 28f * s, card.Y + 132f * s);
                            g.DrawLine(linePen, card.X + 28f * s, card.Y + 194f * s, card.Right - 28f * s, card.Y + 194f * s);
                            g.DrawLine(linePen, card.X + 28f * s, card.Y + 256f * s, card.Right - 28f * s, card.Y + 256f * s);
                        }

                        // Interactive checklist row 1 (Checked - Blue-Purple glow circle + check)
                        DrawCheckRow(g, s, card.X + 34f * s, card.Y + 104f * s, 152f * s, true,
                            Color.FromArgb(255, 10, 132, 255), Color.FromArgb(255, 120, 105, 245));

                        // Interactive checklist row 2 (Checked - Warm Amber circle + check)
                        DrawCheckRow(g, s, card.X + 34f * s, card.Y + 166f * s, 128f * s, true,
                            Color.FromArgb(255, 255, 159, 10), Color.FromArgb(255, 255, 115, 25));

                        // Interactive checklist row 3 (Unchecked ring + subtle text bar)
                        DrawCheckRow(g, s, card.X + 34f * s, card.Y + 228f * s, 104f * s, false,
                            Color.FromArgb(180, 120, 130, 155), Color.FromArgb(180, 120, 130, 155));

                        g.ResetClip();
                        g.SetClip(clip);

                        // Crisp inner rim on glass card
                        using (Pen cRim = new Pen(Color.FromArgb(170, 255, 255, 255), 3f * s))
                            g.DrawPath(cRim, cp);
                    }

                    // Floating glowing spark / luminous nib badge (top-right corner of card)
                    float spX = 368f * s, spY = 128f * s;
                    DrawGlow(g, spX, spY, 70f * s, Color.FromArgb(150, 255, 214, 10));
                    DrawSparkle(g, spX, spY, 26f * s, Color.White);

                    // If setup icon, add a crisp Apple-style blue/emerald download badge at bottom-right
                    if (isSetup)
                    {
                        RectangleF badge = new RectangleF(314f * s, 314f * s, 126f * s, 126f * s);
                        using (GraphicsPath bShadow = new GraphicsPath())
                        {
                            bShadow.AddEllipse(badge.X, badge.Y + 6f * s, badge.Width, badge.Height);
                            using (SolidBrush sb = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                                g.FillPath(sb, bShadow);
                        }
                        using (LinearGradientBrush bb = new LinearGradientBrush(
                            new PointF(badge.Left, badge.Top),
                            new PointF(badge.Right, badge.Bottom),
                            Color.FromArgb(255, 10, 132, 255),
                            Color.FromArgb(255, 48, 209, 88)))
                        {
                            g.FillEllipse(bb, badge);
                        }
                        using (Pen br = new Pen(Color.FromArgb(220, 255, 255, 255), 4.5f * s))
                            g.DrawEllipse(br, badge);

                        // Download arrow inside badge
                        using (Pen arrow = new Pen(Color.White, 11f * s))
                        {
                            arrow.StartCap = LineCap.Round;
                            arrow.EndCap = LineCap.Round;
                            arrow.LineJoin = LineJoin.Round;
                            float cx = badge.X + badge.Width / 2f;
                            float cy = badge.Y + badge.Height / 2f;
                            g.DrawLine(arrow, cx, cy - 28f * s, cx, cy + 20f * s);
                            g.DrawLines(arrow, new PointF[]
                            {
                                new PointF(cx - 22f * s, cy + 2f * s),
                                new PointF(cx, cy + 24f * s),
                                new PointF(cx + 22f * s, cy + 2f * s)
                            });
                        }
                    }

                    // Outer glass rim highlight across squircle
                    g.ResetClip();
                    using (LinearGradientBrush rimGrad = new LinearGradientBrush(
                        new PointF(sq.Left, sq.Top),
                        new PointF(sq.Right, sq.Bottom),
                        Color.FromArgb(150, 255, 255, 255),
                        Color.FromArgb(40, 255, 255, 255)))
                    using (Pen rim = new Pen(rimGrad, 4f * s))
                    {
                        g.DrawPath(rim, clip);
                    }
                }
            }

            if (canvas == size) return hi;

            Bitmap res = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(res))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(hi, new Rectangle(0, 0, size, size));
            }
            hi.Dispose();
            return res;
        }

        static void DrawCheckRow(Graphics g, float s, float x, float cy, float barW, bool isChecked, Color c1, Color c2)
        {
            float r = 17f * s;
            RectangleF circle = new RectangleF(x, cy - r, r * 2f, r * 2f);
            if (isChecked)
            {
                using (LinearGradientBrush cb = new LinearGradientBrush(
                    new PointF(circle.Left, circle.Top),
                    new PointF(circle.Right, circle.Bottom), c1, c2))
                {
                    g.FillEllipse(cb, circle);
                }
                using (Pen cp = new Pen(Color.White, 5.2f * s))
                {
                    cp.StartCap = LineCap.Round;
                    cp.EndCap = LineCap.Round;
                    cp.LineJoin = LineJoin.Round;
                    g.DrawLines(cp, new PointF[]
                    {
                        new PointF(circle.X + 9f * s, cy + 0.5f * s),
                        new PointF(circle.X + 15f * s, cy + 7f * s),
                        new PointF(circle.X + 25.5f * s, cy - 6f * s)
                    });
                }
            }
            else
            {
                using (Pen cp = new Pen(c1, 4f * s))
                    g.DrawEllipse(cp, circle.X + 2f * s, circle.Y + 2f * s, circle.Width - 4f * s, circle.Height - 4f * s);
            }

            // Rounded text bar
            float bx = x + 48f * s;
            float bh = 15f * s;
            using (GraphicsPath bar = RoundedRect(new RectangleF(bx, cy - bh / 2f, barW, bh), bh / 2f))
            using (SolidBrush bb = new SolidBrush(isChecked ? Color.FromArgb(200, 42, 48, 68) : Color.FromArgb(120, 72, 82, 108)))
            {
                g.FillPath(bb, bar);
            }
        }

        static void DrawGlow(Graphics g, float cx, float cy, float radius, Color centerColor)
        {
            RectangleF rect = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(rect);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    ColorBlend cb = new ColorBlend(4);
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(0, centerColor.R, centerColor.G, centerColor.B),
                        Color.FromArgb(centerColor.A / 4, centerColor.R, centerColor.G, centerColor.B),
                        Color.FromArgb((int)(centerColor.A * 0.65), centerColor.R, centerColor.G, centerColor.B),
                        centerColor
                    };
                    cb.Positions = new float[] { 0.0f, 0.38f, 0.72f, 1.0f };
                    pgb.InterpolationColors = cb;
                    g.FillEllipse(pgb, rect);
                }
            }
        }

        static void DrawSparkle(Graphics g, float cx, float cy, float r, Color color)
        {
            float inner = r * 0.28f;
            PointF[] pts = new PointF[]
            {
                new PointF(cx, cy - r),
                new PointF(cx + inner, cy - inner),
                new PointF(cx + r, cy),
                new PointF(cx + inner, cy + inner),
                new PointF(cx, cy + r),
                new PointF(cx - inner, cy + inner),
                new PointF(cx - r, cy),
                new PointF(cx - inner, cy - inner)
            };
            using (SolidBrush sb = new SolidBrush(color))
                g.FillPolygon(sb, pts);
        }

        static GraphicsPath RoundedRect(RectangleF r, float rad)
        {
            float d = rad * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    static class ListExt
    {
        public static int LengthFallback<T>(this List<T> list, int count) { return count; }
    }
}
