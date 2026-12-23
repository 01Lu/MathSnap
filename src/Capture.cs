using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MathSnap
{
    // One frozen desktop bitmap, one borderless overlay. All crop coordinates are
    // in client pixels. The virtual desktop origin can be negative.
    internal sealed partial class CaptureOverlay : Form
    {
        private const int MinimumEdge = 4;
        private const int WmDisplayChange = 0x007E;
        private const int WmDpiChanged = 0x02E0;
        private const uint CopyScreen = 0x00CC0020u | 0x40000000u; // SRCCOPY | CAPTUREBLT
        private static readonly Color Blue = Color.FromArgb(47, 104, 247);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BitBlt(IntPtr dst, int x, int y, int width, int height,
            IntPtr src, int srcX, int srcY, uint flags);

        private readonly Rectangle desktop;
        private Bitmap frozen;
        private Font tipFont;
        private Rectangle lastTip,monitor;
        private float lastScale=1;
        private Point anchor, pointer;
        private Rectangle selection;
        private bool dragging, finished, tooSmall;

        // The caller owns the returned crop even after the form has been disposed.
        internal Bitmap SelectionImage { get; private set; }
        internal Exception CaptureError { get; private set; }

        internal CaptureOverlay() : this(SystemInformation.VirtualScreen) { }
        private CaptureOverlay(Rectangle bounds) : this(Freeze(bounds), bounds) { }

        // Takes ownership of the injected bitmap. Does not access the desktop pixels.
        internal CaptureOverlay(Bitmap frozen, Rectangle bounds)
        {
            if (frozen == null) throw new ArgumentNullException("frozen");
            this.frozen = frozen;
            desktop = bounds;
            try
            {
                if (bounds.Size != frozen.Size)
                    throw new ArgumentException("截图与屏幕尺寸不一致，请重试。", "bounds");
                AutoScaleMode = AutoScaleMode.None;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                KeyPreview = true;
                TopMost = true;
                Text = "MathSnap · 框选截图";
                Cursor = Cursors.Cross;
                MaximumSize = bounds.Size;
                Bounds = bounds;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static Bitmap Freeze(Rectangle bounds)
        {
            if (bounds.IsEmpty || bounds.Width < 1 || bounds.Height < 1)
                throw new InvalidOperationException("未找到可用的显示区域。");
            IntPtr dc = GetDC(IntPtr.Zero);
            if(dc == IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            try { return ReadPixels(dc,bounds); }
            finally { ReleaseDC(IntPtr.Zero,dc); }
        }

        internal static Bitmap ReadPixels(IntPtr src,Rectangle bounds)
        {
            // BitBlt doesn't define the alpha channel. Keep the bitmap opaque.
            var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
            try
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    IntPtr dst = g.GetHdc();
                    try
                    {
                        if (!BitBlt(dst, 0, 0, bounds.Width, bounds.Height, src,
                            bounds.X, bounds.Y, CopyScreen))
                            throw new Win32Exception(Marshal.GetLastWin32Error());
                    }
                    finally { g.ReleaseHdc(dst); }
                }
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        internal static Rectangle Normalize(Point a, Point b, Rectangle bounds)
        {
            int x0 = Math.Max(bounds.Left, Math.Min(a.X, b.X));
            int x1 = Math.Min(bounds.Right, Math.Max(a.X, b.X));
            int y0 = Math.Max(bounds.Top, Math.Min(a.Y, b.Y));
            int y1 = Math.Min(bounds.Bottom, Math.Max(a.Y, b.Y));
            if (x1 <= x0 || y1 <= y0) return Rectangle.Empty;
            return Rectangle.FromLTRB(x0, y0, x1, y1);
        }

        private Rectangle CropAt(Point p)
        {
            // A cursor at the desktop's last pixel must be able to include that pixel.
            Point a = anchor;
            if (p.X > a.X && p.X == frozen.Width - 1) p.X++;
            if (p.Y > a.Y && p.Y == frozen.Height - 1) p.Y++;
            if (a.X > p.X && a.X == frozen.Width - 1) a.X++;
            if (a.Y > p.Y && a.Y == frozen.Height - 1) a.Y++;
            return Normalize(a, p, new Rectangle(Point.Empty, frozen.Size));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = desktop;
            if (ClientSize != desktop.Size || Location != desktop.Location)
            {
                CaptureError = new InvalidOperationException("截图窗口未能覆盖全部屏幕，请检查显示设置后重试。");
                CancelCapture();
                return;
            }
            pointer = PointToClient(System.Windows.Forms.Cursor.Position);
            Activate();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (finished) return;
            if (e.Button == MouseButtons.Right) { CancelCapture(); return; }
            if (e.Button != MouseButtons.Left || dragging) return;
            anchor = pointer = e.Location;
            pressed=ButtonAt(pointer);
            if(pressed!=0){Invalidate(toolbar);return;}
            startRect=selection;
            handle=Hit(pointer);
            dragging = true;
            tooSmall = false;
            if(handle==0)selection=Rectangle.Empty;
            toolbar=Rectangle.Empty;
            if (Visible) Capture = true;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (finished || e.Location == pointer) return;
            Rectangle before=selection;
            pointer = e.Location;
            if(!dragging&&!selection.IsEmpty){
                Cursor=CursorAt(pointer);
                int hover=ButtonAt(pointer);
                if(hover!=hovered){hovered=hover;Invalidate(toolbar);}
                return;
            }
            if (dragging) selection = ResizeAt(pointer);
            Invalidate(Dirty(before,selection,lastTip,pointer,lastScale,dragging,ClientRectangle));
        }

        internal static Rectangle Dirty(Rectangle before,Rectangle after,Rectangle tip,Point p,float scale,bool active,Rectangle bounds)
        {
            int w=(int)Math.Ceiling((active?205:410)*scale),h=(int)Math.Ceiling(86*scale);
            var area=new Rectangle(p.X-w,p.Y-h,2*w,2*h);
            if(!tip.IsEmpty)area=Rectangle.Union(area,tip);
            if(!before.IsEmpty)area=Rectangle.Union(area,before);
            if(!after.IsEmpty)area=Rectangle.Union(area,after);
            area.Inflate((int)(10*scale),(int)(10*scale));
            return Rectangle.Intersect(area,bounds);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (finished || e.Button != MouseButtons.Left) return;
            if(pressed!=0){
                int button=pressed;
                pressed=0;
                if(ButtonAt(e.Location)==button){
                    if(button==1)CancelCapture();else ConfirmCapture();
                }else Invalidate(toolbar);
                return;
            }
            if(!dragging)return;
            dragging = false;
            pointer = e.Location;
            selection = ResizeAt(pointer);
            if (Capture) Capture = false;
            if (selection.Width < MinimumEdge || selection.Height < MinimumEdge)
            {
                selection = Rectangle.Empty;
                tooSmall = true;
                Invalidate();
                return;
            }
            PlaceToolbar();
            Cursor=CursorAt(pointer);
            Invalidate();
        }

        private void ConfirmCapture()
        {
            if(finished||dragging||selection.IsEmpty)return;
            try
            {
                SelectionImage = frozen.Clone(selection, frozen.PixelFormat);
            }
            catch (Exception ex)
            {
                CaptureError = ex;
                CancelCapture();
                return;
            }
            finished = true;
            DialogResult = DialogResult.OK;
        }

        private void CancelCapture()
        {
            if (finished) return;
            finished = true;
            dragging = false;
            if (Capture) Capture = false;
            DialogResult = DialogResult.Cancel;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if(keyData==Keys.Enter){ConfirmCapture();return true;}
            if ((keyData & Keys.KeyCode) != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
            CancelCapture();
            return true;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            CancelCapture();
            base.OnDeactivate(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (dragging && !Capture) CancelCapture();
            base.OnMouseCaptureChanged(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmDisplayChange && Visible) CancelCapture();
            // A DPI suggestion would move/resize the overlay relative to the bitmap.
            if (m.Msg == WmDpiChanged && frozen != null) { m.Result = IntPtr.Zero; return; }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (frozen == null) return;
            Graphics g = e.Graphics;
            var clip=Rectangle.Intersect(new Rectangle(Point.Empty,frozen.Size),e.ClipRectangle);
            if(clip.Width<=0||clip.Height<=0)return;
            g.SmoothingMode=SmoothingMode.None;
            g.DrawImage(frozen,clip,clip,GraphicsUnit.Pixel);
            GraphicsState state = g.Save();
            if (!selection.IsEmpty) g.ExcludeClip(selection);
            using (Brush shade = new SolidBrush(Color.FromArgb(86, 13, 28, 54)))
                g.FillRectangle(shade, e.ClipRectangle);
            g.Restore(state);
            float scale = Math.Max(1f, g.DpiX / 96f);
            if (!selection.IsEmpty)
            {
                using(var halo=new Pen(Color.FromArgb(190,255,255,255),4*scale))g.DrawRectangle(halo,selection);
                using (Pen frame = new Pen(Blue, 2 * scale))
                {
                    g.DrawRectangle(frame, selection);
                    frame.Width = scale;
                    int size = (int)Math.Round(8 * scale);
                    foreach (int x in new[] { selection.Left, selection.Left+selection.Width/2, selection.Right })
                    foreach (int y in new[] { selection.Top, selection.Top+selection.Height/2, selection.Bottom })
                    {
                        if(x!=selection.Left&&x!=selection.Right&&y!=selection.Top&&y!=selection.Bottom)continue;
                        var grip = new Rectangle(x - size / 2, y - size / 2, size, size);
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.FillEllipse(Brushes.White, grip);
                        g.DrawEllipse(frame, grip);
                    }
                }
            }
            DrawTip(g, scale);
        }

        private void DrawTip(Graphics g, float scale)
        {
            string label = dragging
                ? selection.Width + " × " + selection.Height + " px"
                : (tooSmall ? "选区过小，请重新框选" : "拖动框选截图") + "    Esc 或右键取消";
            if(tipFont==null||lastScale!=scale){
                if(tipFont!=null)tipFont.Dispose();
                lastScale=scale;tipFont=new Font("Microsoft YaHei UI",13*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            }
            if(!dragging&&!selection.IsEmpty){
                lastTip=Rectangle.Empty;
                DrawActions(g,scale);
                return;
            }
            var font=tipFont;
            {
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
                Size text = TextRenderer.MeasureText(g, label, font, Size.Empty, flags);
                int pad = (int)Math.Round(7 * scale), gap = 3 * pad;
                int w = text.Width + 3 * pad, h = text.Height + 2 * pad;
                var pt = new Point(pointer.X + desktop.X, pointer.Y + desktop.Y);
                if(!monitor.Contains(pt))monitor=Screen.FromPoint(pt).Bounds;
                Rectangle screen=monitor;
                screen.Offset(-desktop.X, -desktop.Y);
                int x = pointer.X + gap, y = pointer.Y + gap;
                if (x + w > screen.Right) x = pointer.X - gap - w;
                if (y + h > screen.Bottom) y = pointer.Y - gap - h;
                var tip = new Rectangle(Math.Max(screen.Left, x), Math.Max(screen.Top, y), w, h);
                lastTip=tip;
                using (var path = new GraphicsPath())
                using (var brush = new LinearGradientBrush(tip,dragging?Color.FromArgb(60,124,255):Color.FromArgb(36,56,92),dragging?Color.FromArgb(26,76,232):Color.FromArgb(20,36,67),70f))
                {
                    int d = 2 * pad;
                    path.AddArc(tip.Left, tip.Top, d, d, 180, 90);
                    path.AddArc(tip.Right - d, tip.Top, d, d, 270, 90);
                    path.AddArc(tip.Right - d, tip.Bottom - d, d, d, 0, 90);
                    path.AddArc(tip.Left, tip.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillPath(brush, path);
                }
                TextRenderer.DrawText(g, label, font, tip, Color.White, flags);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && frozen != null)
            {
                if(tipFont!=null)tipFont.Dispose();
                frozen.Dispose();
                frozen = null;
            }
            base.Dispose(disposing);
        }
    }
}
