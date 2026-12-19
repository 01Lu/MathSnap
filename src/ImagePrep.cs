using System;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal static class ImagePrep
    {
        // Work on a fresh buffer. Never binarize or discard small components.
        internal static BitmapSource Apply(BitmapSource image,Preferences p,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            int w=image.PixelWidth,h=image.PixelHeight;
            if(!p.Enhance || (long)w*h>8000000 || w<4 || h<4)return image;
            var pixels=new byte[w*h*4];
            new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0).CopyPixels(pixels,w*4,0);
            var gray=new byte[w*h];
            int[] edge=new int[256];
            int n=0;
            for(int y=0;y<h;y++)
            {
                token.ThrowIfCancellationRequested();
                for(int x=0;x<w;x++)
                {
                    int k=y*w+x,i=k*4,a=pixels[i+3];
                    int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
                    // Avoid flattening transparent backgrounds and color-coded symbols.
                    if(a<255 || Math.Max(r,Math.Max(b,g))-Math.Min(r,Math.Min(b,g))>65)return image;
                    int v=(77*r+150*g+29*b+128)/256;
                    gray[k]=(byte)v;
                    if(y==0||x==0||y==h-1||x==w-1){edge[v]++;n++;}
                }
            }
            int bg=0;
            for(int i=1;i<256;i++)if(edge[i]>edge[bg])bg=i;
            if(edge[bg]*2<n || (bg>70&&bg<185) || (bg<=70&&!p.InvertDark))return image;
            int left=w,right=-1,top=h,bottom=-1,max=0;
            for(int y=0;y<h;y++)
            {
                token.ThrowIfCancellationRequested();
                for(int x=0;x<w;x++)
                {
                    int d=(bg-gray[y*w+x])*(bg<=70?-1:1);
                    if(d<0)return image;
                    if(d==0)continue;
                    max=Math.Max(max,d);left=Math.Min(x,left);right=Math.Max(x,right);
                    top=Math.Min(y,top);bottom=Math.Max(y,bottom);
                }
            }
            if(max<10)return image;
            if(!p.TrimWhite){left=0;right=w-1;top=0;bottom=h-1;}
            int cw=right-left+1,ch=bottom-top+1;
            int scale=p.Enlarge && ch<80 && cw<=1400 ? 2:1;
            const int pad=10;
            int width=cw*scale+2*pad,height=ch*scale+2*pad;
            if(width>16000 || height>16000 || (long)width*height>9000000)return image;
            var dst=new byte[width*height];
            double gain=p.Contrast?Math.Min(3.0,255.0/max):1;
            for(int y=0;y<height;y++)
            {
                token.ThrowIfCancellationRequested();
                for(int x=0;x<width;x++)
                {
                    int value=255;
                    if(x>=pad && y>=pad && x<width-pad && y<height-pad)
                    {
                        int k=(top+(y-pad)/scale)*w+left+(x-pad)/scale;
                        value=255-(int)Math.Round(Math.Abs(bg-gray[k])*gain);
                    }
                    dst[y*width+x]=(byte)value;
                }
            }
            var result=BitmapSource.Create(width,height,96,96,PixelFormats.Gray8,null,dst,width);
            result.Freeze();return result;
        }
    }
}
