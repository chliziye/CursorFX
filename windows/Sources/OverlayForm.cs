using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CursorFX
{
    /// <summary>
    /// Transparent, click-through, per-pixel-alpha layered overlay window.
    /// Dynamically sizes to the tight bounding box of active FX for minimal CPU/GPU cost
    /// and seamless multi-monitor support (including negative virtual coordinates).
    /// </summary>
    public sealed class OverlayForm : Form
    {
        private Bitmap _emptyPixel;
        private bool _isCleared = true;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(0, 0, 1, 1);

            _emptyPixel = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TRANSPARENT
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _emptyPixel != null)
            {
                _emptyPixel.Dispose();
                _emptyPixel = null;
            }
            base.Dispose(disposing);
        }

        public void ClearSurface()
        {
            if (_isCleared || !IsHandleCreated) return;
            PushBitmap(_emptyPixel, 0, 0);
            _isCleared = true;
        }

        public void RenderState(FXState state, FXSettings settings)
        {
            if (!IsHandleCreated) return;

            if (!settings.Enabled)
            {
                ClearSurface();
                return;
            }

            bool hasTrail = settings.ShowTrail && state.Trail.Count >= 2;
            bool hasParticles = settings.ShowParticles && state.Particles.Count > 0;
            bool hasRipples = settings.ShowRipples && state.Ripples.Count > 0;

            if (!hasTrail && !hasParticles && !hasRipples)
            {
                ClearSurface();
                return;
            }

            float scale = FXThemeHelper.GetScaleMultiplier(settings.Scale);

            // Compute tight virtual-screen bounding box around all active elements
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            if (hasTrail)
            {
                float pad = 18f * scale;
                for (int i = 0; i < state.Trail.Count; i++)
                {
                    TrailPoint tp = state.Trail[i];
                    if (tp.X - pad < minX) minX = tp.X - pad;
                    if (tp.Y - pad < minY) minY = tp.Y - pad;
                    if (tp.X + pad > maxX) maxX = tp.X + pad;
                    if (tp.Y + pad > maxY) maxY = tp.Y + pad;
                }
            }

            if (hasParticles)
            {
                float pad = 16f * scale;
                for (int i = 0; i < state.Particles.Count; i++)
                {
                    SparkParticle p = state.Particles[i];
                    if (p.X - pad < minX) minX = p.X - pad;
                    if (p.Y - pad < minY) minY = p.Y - pad;
                    if (p.X + pad > maxX) maxX = p.X + pad;
                    if (p.Y + pad > maxY) maxY = p.Y + pad;
                }
            }

            if (hasRipples)
            {
                float pad = 68f * scale;
                for (int i = 0; i < state.Ripples.Count; i++)
                {
                    ClickRipple r = state.Ripples[i];
                    if (r.X - pad < minX) minX = r.X - pad;
                    if (r.Y - pad < minY) minY = r.Y - pad;
                    if (r.X + pad > maxX) maxX = r.X + pad;
                    if (r.Y + pad > maxY) maxY = r.Y + pad;
                }
            }

            int left = (int)Math.Floor(minX);
            int top = (int)Math.Floor(minY);
            int width = (int)Math.Ceiling(maxX) - left;
            int height = (int)Math.Ceiling(maxY) - top;

            if (width <= 0 || height <= 0)
            {
                ClearSurface();
                return;
            }

            // Clamp extreme bounding boxes (e.g. instant teleport across dual 4K screens)
            Rectangle virtualBounds = SystemInformation.VirtualScreen;
            int clampedLeft = Math.Max(virtualBounds.Left, left);
            int clampedTop = Math.Max(virtualBounds.Top, top);
            int clampedRight = Math.Min(virtualBounds.Right, left + width);
            int clampedBottom = Math.Min(virtualBounds.Bottom, top + height);

            width = clampedRight - clampedLeft;
            height = clampedBottom - clampedTop;
            if (width <= 0 || height <= 0)
            {
                ClearSurface();
                return;
            }

            left = clampedLeft;
            top = clampedTop;

            using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.Transparent);

                double now = state.CurrentTime;
                FXTheme theme = settings.Theme;

                if (hasTrail)
                {
                    DrawTrail(g, state, now, theme, scale, left, top);
                }
                if (hasParticles)
                {
                    DrawParticles(g, state, now, theme, scale, left, top);
                }
                if (hasRipples)
                {
                    DrawRipples(g, state, now, theme, scale, left, top);
                }

                PushBitmap(bmp, left, top);
                _isCleared = false;
            }
        }

        private void DrawTrail(Graphics g, FXState state, double now, FXTheme theme, float scale, int originX, int originY)
        {
            const double maxAge = 0.24;
            int count = state.Trail.Count;
            if (count < 2) return;

            double timePhase = now * 0.32;
            Color core = FXThemeHelper.CoreHighlightColor;

            for (int i = 1; i < count; i++)
            {
                TrailPoint p0 = state.Trail[i - 1];
                TrailPoint p1 = state.Trail[i];

                double age = now - p1.CreatedAt;
                double life = Math.Max(0.0, Math.Min(1.0, 1.0 - age / maxAge));
                double t = (double)i / (double)(count - 1);
                double weight = Math.Pow(life, 1.2) * Math.Pow(t, 1.3);
                if (weight <= 0.02) continue;

                Color segColor = FXThemeHelper.SampleColor(theme, timePhase + (1.0 - t) * 0.65);

                float x0 = p0.X - originX;
                float y0 = p0.Y - originY;
                float x1 = p1.X - originX;
                float y1 = p1.Y - originY;

                // Pass 1: Outer soft glow
                int aGlow = FXThemeHelper.ClampByte((int)(0.22 * weight * 255));
                using (Pen penGlow = new Pen(Color.FromArgb(aGlow, segColor), (float)((8.0 * weight + 0.9) * scale)))
                {
                    penGlow.StartCap = LineCap.Round;
                    penGlow.EndCap = LineCap.Round;
                    g.DrawLine(penGlow, x0, y0, x1, y1);
                }

                // Pass 2: Vibrant mid ribbon
                int aMid = FXThemeHelper.ClampByte((int)(0.64 * weight * 255));
                using (Pen penMid = new Pen(Color.FromArgb(aMid, segColor), (float)((2.8 * weight + 0.5) * scale)))
                {
                    penMid.StartCap = LineCap.Round;
                    penMid.EndCap = LineCap.Round;
                    g.DrawLine(penMid, x0, y0, x1, y1);
                }

                // Pass 3: Luminous hairline core
                int aCore = FXThemeHelper.ClampByte((int)(0.84 * weight * 255));
                using (Pen penCore = new Pen(Color.FromArgb(aCore, core), (float)((1.05 * weight + 0.25) * scale)))
                {
                    penCore.StartCap = LineCap.Round;
                    penCore.EndCap = LineCap.Round;
                    g.DrawLine(penCore, x0, y0, x1, y1);
                }
            }
        }

        private void DrawParticles(Graphics g, FXState state, double now, FXTheme theme, float scale, int originX, int originY)
        {
            Color core = FXThemeHelper.CoreHighlightColor;

            for (int i = 0; i < state.Particles.Count; i++)
            {
                SparkParticle p = state.Particles[i];
                double progress = (now - p.CreatedAt) / p.Lifetime;
                if (progress < 0.0 || progress >= 1.0) continue;

                double fadeIn = Math.Min(1.0, progress / 0.12);
                double alpha = fadeIn * Math.Pow(1.0 - progress, 1.65);
                float r = (float)(p.Radius * scale * (1.0 - 0.45 * progress));
                if (r < 0.4f) continue;

                float lx = p.X - originX;
                float ly = p.Y - originY;
                Color c = FXThemeHelper.SampleColor(theme, p.ColorPhase);

                // Soft outer aura
                float glowR = r * 2.5f;
                int aGlow = FXThemeHelper.ClampByte((int)(0.34 * alpha * 255));
                using (SolidBrush bGlow = new SolidBrush(Color.FromArgb(aGlow, c)))
                {
                    g.FillEllipse(bGlow, lx - glowR, ly - glowR, glowR * 2f, glowR * 2f);
                }

                int aCore = FXThemeHelper.ClampByte((int)(0.90 * alpha * 255));
                using (SolidBrush bCore = new SolidBrush(Color.FromArgb(aCore, core)))
                {
                    if (p.IsStar)
                    {
                        DrawFourPointStar(g, bCore, lx, ly, r * 1.9f, r * 0.34f);
                    }
                    else
                    {
                        float cr = r * 0.85f;
                        g.FillEllipse(bCore, lx - cr, ly - cr, cr * 2f, cr * 2f);
                    }
                }
            }
        }

        private static void DrawFourPointStar(Graphics g, Brush brush, float cx, float cy, float outerR, float innerR)
        {
            PointF[] pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4.0;
                float rad = (i % 2 == 0) ? outerR : innerR;
                pts[i] = new PointF(cx + (float)(Math.Cos(angle) * rad), cy + (float)(Math.Sin(angle) * rad));
            }
            g.FillPolygon(brush, pts);
        }

        private void DrawRipples(Graphics g, FXState state, double now, FXTheme theme, float scale, int originX, int originY)
        {
            for (int i = 0; i < state.Ripples.Count; i++)
            {
                ClickRipple ripple = state.Ripples[i];
                double progress = (now - ripple.CreatedAt) / ripple.Duration;
                if (progress < 0.0 || progress >= 1.0) continue;

                double eased = 1.0 - Math.Pow(1.0 - progress, 3.2);
                double fade = Math.Pow(1.0 - progress, 1.55);

                Color color = (ripple.Kind == RippleKind.RightClick)
                    ? FXThemeHelper.GetRightClickColor(theme)
                    : FXThemeHelper.SampleColor(theme, ripple.ColorPhase + progress * 0.25);
                Color echoColor = FXThemeHelper.SampleColor(theme, ripple.ColorPhase + 0.45);

                float maxRadius = (ripple.Kind == RippleKind.RightClick ? 44f : 40f) * scale;
                float radius = (5f * scale) + (float)(eased * maxRadius);
                float lx = ripple.X - originX;
                float ly = ripple.Y - originY;

                int aGlow = FXThemeHelper.ClampByte((int)(0.28 * fade * 255));
                using (Pen penGlow = new Pen(Color.FromArgb(aGlow, color), (float)((6.0 * (1.0 - 0.5 * progress)) * scale)))
                {
                    g.DrawEllipse(penGlow, lx - radius, ly - radius, radius * 2f, radius * 2f);
                }

                int aMain = FXThemeHelper.ClampByte((int)(0.88 * fade * 255));
                using (Pen penMain = new Pen(Color.FromArgb(aMain, color), (float)((1.75 * (1.0 - 0.45 * progress)) * scale)))
                {
                    g.DrawEllipse(penMain, lx - radius, ly - radius, radius * 2f, radius * 2f);
                }

                if (progress < 0.74)
                {
                    double ip = progress / 0.74;
                    double ie = 1.0 - Math.Pow(1.0 - ip, 2.6);
                    double ifa = Math.Pow(1.0 - ip, 1.8);
                    float ir = (3f * scale) + (float)(ie * (maxRadius * 0.60));
                    int aEcho = FXThemeHelper.ClampByte((int)(0.75 * ifa * 255));
                    using (Pen penEcho = new Pen(Color.FromArgb(aEcho, echoColor), 1.15f * scale))
                    {
                        g.DrawEllipse(penEcho, lx - ir, ly - ir, ir * 2f, ir * 2f);
                    }
                }
            }
        }

        private void PushBitmap(Bitmap bmp, int left, int top)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.POINT ptDst = new NativeMethods.POINT { X = left, Y = top };
                NativeMethods.SIZE size = new NativeMethods.SIZE { CX = bmp.Width, CY = bmp.Height };
                NativeMethods.POINT ptSrc = new NativeMethods.POINT { X = 0, Y = 0 };
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION
                {
                    BlendOp = NativeMethods.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = NativeMethods.AC_SRC_ALPHA
                };

                NativeMethods.UpdateLayeredWindow(
                    Handle,
                    screenDc,
                    ref ptDst,
                    ref size,
                    memDc,
                    ref ptSrc,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA
                );
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }
}
