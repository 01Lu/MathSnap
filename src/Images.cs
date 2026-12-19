using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using Drawing = System.Drawing;

namespace MathSnap
{
    internal sealed class Shot
    {
        internal readonly BitmapSource Image;
        internal readonly string Id;
        internal readonly DateTime Created;
        internal readonly string Origin;
        internal string Title = "";
        internal System.Windows.Media.Drawing Thumb;
        internal string ThumbTex;
        internal Size ThumbSize;
        internal long? DurationMs;
        internal string Alternative="";
        internal bool Favorite;
        internal bool SessionOnly;
        internal string Latex="", ModelName="", Error="";
        internal bool IsRecognized { get {return Latex.Length>0 && Error.Length==0;} }
        internal string Dimensions { get { return Image.PixelWidth + " × " + Image.PixelHeight + " px"; } }
        internal long Cost { get { return (long)Image.PixelWidth * Image.PixelHeight * 4; } }
        internal Shot(BitmapSource image, string origin)
            : this(image, origin, Guid.NewGuid().ToString("N"), DateTime.Now) { }
        internal Shot(BitmapSource image, string origin, string id, DateTime created)
        {
            Id = id;
            Created = created;
            Image = image;
            Origin = origin;
        }
    }

    internal static class Pictures
    {
        internal static void CheckSize(int width, int height)
        {
            if (width <= 0 || height <= 0 || (long)width * height > 48000000)
                throw new InvalidDataException("图片尺寸超出范围，请选择不超过 4800 万像素的图片。");
        }

        // Own the pixels before releasing GDI and clipboard objects.
        internal static BitmapSource FromScreen(Drawing.Bitmap bitmap)
        {
            CheckSize(bitmap.Width, bitmap.Height);
            var area = new Drawing.Rectangle(0,0,bitmap.Width,bitmap.Height);
            var data = bitmap.LockBits(area, Drawing.Imaging.ImageLockMode.ReadOnly, Drawing.Imaging.PixelFormat.Format32bppRgb);
            try
            {
                var image = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Bgr32, null,
                    data.Scan0, checked(data.Stride * bitmap.Height), data.Stride);
                image.Freeze();
                return image;
            }
            finally { bitmap.UnlockBits(data); }
        }

        internal static BitmapSource Decode(Stream source)
        {
            var decoder = BitmapDecoder.Create(source,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand);
            BitmapSource frame = decoder.Frames[0];
            CheckSize(frame.PixelWidth,frame.PixelHeight);
            BitmapSource image = new WriteableBitmap(new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0));
            image.Freeze();
            return image;
        }

        internal static BitmapSource ReadClipboard()
        {
            // Only request standard image data; do not deserialize custom clipboard objects.
            var item = Clipboard.GetDataObject();
            if (item == null) return null;
            if (item.GetDataPresent("PNG",false))
            {
                try {
                    var png = item.GetData("PNG",false) as Stream;
                    if (png != null && png.CanSeek) { png.Position=0; return Decode(png); }
                }
                catch (Exception ex) {
                    if (!(ex is NotSupportedException || ex is IOException || ex is FileFormatException || ex is ArgumentException || ex is COMException))
                        throw;
                }
            }
            var frame = Clipboard.GetImage();
            if(frame == null) return null;
            CheckSize(frame.PixelWidth,frame.PixelHeight);
            // Some older programs leave the alpha channel of CF_BITMAP all zeroes.
            var pixels = new WriteableBitmap(new FormatConvertedBitmap(frame,PixelFormats.Bgr32,null,0));
            pixels.Freeze();
            return pixels;
        }

        internal static void WritePng(BitmapSource image, Stream stream)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(image));
            enc.Save(stream);
        }

        internal static DataObject ForClipboard(BitmapSource image)
        {
            var contents = new DataObject();
            var png = new MemoryStream();
            WritePng(image,png);
            png.Position = 0;
            contents.SetData("PNG",png,false);
            contents.SetImage(image);
            return contents;
        }

        internal static void Copy(BitmapSource image)
        {
            // WPF flushes the formats to the system so paste also works after exit.
            Clipboard.SetDataObject(ForClipboard(image),true);
        }

        internal static string Save(BitmapSource image, string folder)
        {
            var dir = Directory.CreateDirectory(folder);
            if ((dir.Attributes & FileAttributes.ReparsePoint)!=0)
                throw new IOException("保存目录是链接，请使用项目中的普通文件夹。");
            string name = "MathSnap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" +
                          Guid.NewGuid().ToString("N").Substring(0,5) + ".png";
            string file=Path.Combine(dir.FullName,name);
            using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                WritePng(image,stream);
            return name;
        }
    }
}
